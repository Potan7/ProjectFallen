using System;
using Cysharp.Text;
using R3;
using Runtime.Game.Card;
using Runtime.Game.UI.Player;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Game.UI.GamePlay
{
    public class GameUIView : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private Button rollDiceButton;
        [SerializeField] private CardUseWindowView cardUseWindow;
        [SerializeField] private GameLogWindowView gameLogWindow;

        [SerializeField] private GameObject actionCardLimitNotice;

        [Header("Toilet Ghost")]
        [SerializeField] private GameObject toiletGhostOverlay;
        [SerializeField] private AudioSource toiletGhostAudio;

        [Header("Card")]
        [SerializeField] private HandCardContainerView handCards;
        [SerializeField] private CardDetailView cardDetailView;
        [SerializeField] private PlayerProfileContainerView playerProfiles;

        [Header("Trap Tooltip")]
        [SerializeField] private GameObject trapTooltipRoot;
        [SerializeField] private RectTransform trapTooltipRect;
        [SerializeField] private Image trapTooltipCardImage;
        [SerializeField] private TextMeshProUGUI trapTooltipTitleText;
        [SerializeField] private TextMeshProUGUI trapTooltipDescriptionText;

        private const float TrapTooltipWidth = 500f;
        private const float TrapTooltipHeight = 290f;

        private Action<int> _cachedCardClickHandler;
        private Action _onToiletGhostHidden;
        private int _playerId = -1;
        private int _activeTrapTooltipInstanceId;
        private ICardDatabase _cardDatabase;
        private NetworkSession _networkSession;
        private LocalPlayerContext _localPlayerContext;
        private RectTransform _canvasRect;

        public Observable<Unit> OnRollDiceClicked => rollDiceButton.onClick.AsObservable();
        private readonly Subject<int> _onCardClickedSubject = new();
        public Observable<int> OnCardClicked => _onCardClickedSubject.AsObservable();
        private readonly Subject<CardDragUseRequest> _onCardDragUseSubject = new();
        public Observable<CardDragUseRequest> OnCardDragUse => _onCardDragUseSubject;

        public CardUseWindowView CardUseWindow => cardUseWindow;
        public GameLogWindowView GameLogWindow => gameLogWindow;

        [Inject]
        public void ConstructTrapTooltip(
            ICardDatabase cardDatabase,
            NetworkSession networkSession,
            LocalPlayerContext localPlayerContext)
        {
            _cardDatabase = cardDatabase;
            _networkSession = networkSession;
            _localPlayerContext = localPlayerContext;
        }

        private void Awake()
        {
            _canvasRect = transform as RectTransform;
            _cachedCardClickHandler = OnClickCard;
            DisableGameInput();
            handCards.SetDragUseCallback(_onCardDragUseSubject.OnNext);
            ShowActionCardLimitNotice(false);
            if (toiletGhostOverlay != null)
                toiletGhostOverlay.SetActive(false);
            if (trapTooltipRoot != null)
                trapTooltipRoot.SetActive(false);
        }

        public void ShowToiletGhost(Action onHidden)
        {
            _onToiletGhostHidden = onHidden;
            if (toiletGhostOverlay != null)
            {
                toiletGhostOverlay.transform.SetAsLastSibling();
                toiletGhostOverlay.SetActive(true);
                CancelInvoke(nameof(HideToiletGhost));
                Invoke(nameof(HideToiletGhost), 1.5f);
            }
            else
            {
                HideToiletGhost();
            }

            toiletGhostAudio?.Play();
        }

        public void UpdateCurrentPlayer(int playerId)
        {
            bool canRoll = _playerId >= 0 && playerId == _playerId;
            rollDiceButton.interactable = canRoll;
            rollDiceButton.gameObject.SetActive(canRoll);
        }

        public void DisableGameInput()
        {
            rollDiceButton.interactable = false;
            rollDiceButton.gameObject.SetActive(false);
        }

        public void SetPlayerId(int playerId)
        {
            _playerId = playerId;
        }

        public void ShowActionCardLimitNotice(bool show)
        {
            actionCardLimitNotice.SetActive(show);
        }

        public void AddHandCard(HandCard handCard, CardData card,
            Runtime.Game.UI.Common.UICardView.DrawOrigin? drawOrigin = null,
            RectTransform sourceProfile = null) =>
            handCards.Add(handCard, card, null, drawOrigin, sourceProfile);
        public void RemoveHandCard(int instanceId, RectTransform destinationProfile = null) =>
            handCards.Remove(instanceId, destinationProfile);
        public void ClearHandCards() => handCards.ClearImmediate();
        public void SetHandCardFilter(Predicate<int> usabilityFilter) => handCards.SetUsabilityFilter(usabilityFilter);
        public void ShowAllHandCards() => handCards.ShowAll();

        public bool TryTakeHandCardTransform(int instanceId, out RectTransform cardTransform)
        {
            return handCards.TryTakeCardTransform(instanceId, out cardTransform);
        }

        public void ConfigureCardDetails(DraftWindowView draftWindow)
        {
            handCards.SetDetailCallbacks(cardDetailView.Show, cardDetailView.Hide);
            cardUseWindow.SetDetailCallbacks(cardDetailView.Show, cardDetailView.Hide);
            draftWindow.SetDetailCallbacks(cardDetailView.Show, cardDetailView.Hide);
            if (gameLogWindow != null && cardUseWindow != null)
                gameLogWindow.ConfigureMiniCardLog(cardUseWindow.CardViewPrefab, cardDetailView.ShowWithContext, cardDetailView.Hide);
        }

        public void AppendMainCardLog(CardData card, in CardUseAnnouncement announcement)
        {
            bool isConcealed = card == null || string.IsNullOrEmpty(announcement.NamespaceId) ||
                announcement.IsConcealed && announcement.PlayerId != _localPlayerContext?.CurrentPlayerId;
            // 함정 발동 대상은 설치자가 아니라 함정을 밟은 플레이어입니다.
            bool isTrapTrigger = announcement.RootIsTrapTrigger && announcement.EntryId == announcement.RootEntryId;
            CardUseSelection selection = isTrapTrigger
                ? announcement.RootSelection
                : announcement.Selection;
            var selectionMode = card?.targetSelector?.SelectionMode;
            bool hasTarget = !isConcealed && selection.IsValid &&
                (isTrapTrigger || selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectPlayer ||
                 selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile);
            int targetId = hasTarget ? selection.PlayerId : -1;
            string target = targetId == announcement.PlayerId ? "자신" : GetPlayerName(targetId);
            if (hasTarget && selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile && selection.TileIndex >= 0)
                target += $" {selection.TileIndex + 1}번 칸";
            Image casterImage = null;
            Image targetImage = null;
            if (playerProfiles != null)
            {
                if (playerProfiles.TryGetPlayerProfile(announcement.PlayerId, out PlayerProfileView casterProfile))
                    casterImage = casterProfile.ProfileImage;
                if (hasTarget && playerProfiles.TryGetPlayerProfile(targetId, out PlayerProfileView targetProfile))
                    targetImage = targetProfile.ProfileImage;
            }
            string summary = $"사용: {GetPlayerName(announcement.PlayerId)}";
            if (isConcealed)
                summary += " · 비밀 카드 시전";
            else if (hasTarget)
                summary += $" → 대상: {target}";
            gameLogWindow.AppendCardLog(card, summary, casterImage, targetImage, isConcealed);
        }

        public void ShowTrapDetail(TrapCardDisplayData trap)
        {
            if (trapTooltipRoot == null)
                return;

            string ownerName = GetPlayerName(trap.OwnerPlayerId);
            CardData revealedCard = null;
            if ((trap.IsPersistentEffect || (_localPlayerContext != null &&
                trap.OwnerPlayerId == _localPlayerContext.CurrentPlayerId)) &&
                !string.IsNullOrWhiteSpace(trap.CardNamespaceId))
            {
                _cardDatabase.TryGetCardData(trap.CardNamespaceId, out revealedCard);
            }

            _activeTrapTooltipInstanceId = trap.InstanceId;
            trapTooltipCardImage.sprite = revealedCard?.cardImage;
            trapTooltipCardImage.enabled = revealedCard?.cardImage != null;

            if (revealedCard != null)
            {
                trapTooltipTitleText.SetText(revealedCard.cardName);
                trapTooltipDescriptionText.SetText(
                    string.IsNullOrWhiteSpace(revealedCard.cardDetailedDescription)
                        ? revealedCard.cardDescription
                        : $"{revealedCard.cardDescription}\n{revealedCard.cardDetailedDescription}");
                if (trap.IsPersistentEffect)
                    trapTooltipDescriptionText.SetText(
                        $"{trapTooltipDescriptionText.text}\n{_networkSession.FormatBotReferences(trap.StatusText)}");
            }
            else
            {
                trapTooltipTitleText.SetText("설치된 함정카드");
                trapTooltipDescriptionText.SetText(
                    ZString.Format("시전자: {0}", ownerName));
            }

            trapTooltipRoot.SetActive(true);
            trapTooltipRoot.transform.SetAsLastSibling();
            FollowTrapTooltipPointer();
        }

        public void HideTrapDetail(TrapCardDisplayData trap)
        {
            if (trapTooltipRoot != null && _activeTrapTooltipInstanceId == trap.InstanceId)
                trapTooltipRoot.SetActive(false);
        }

        private void Update() => FollowTrapTooltipPointer();

        private void FollowTrapTooltipPointer()
        {
            if (trapTooltipRoot == null ||
                !trapTooltipRoot.activeSelf ||
                trapTooltipRect == null ||
                Mouse.current == null)
            {
                return;
            }

            if (_canvasRect == null ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _canvasRect,
                    Mouse.current.position.ReadValue(),
                    null,
                    out Vector2 pointer))
            {
                return;
            }

            Rect bounds = _canvasRect.rect;
            Vector2 position = pointer + new Vector2(18f, -18f);
            position.x = Mathf.Clamp(position.x, bounds.xMin, bounds.xMax - TrapTooltipWidth);
            position.y = Mathf.Clamp(position.y, bounds.yMin + TrapTooltipHeight, bounds.yMax);
            trapTooltipRect.anchoredPosition = position;
        }

        private string GetPlayerName(int playerId)
        {
            PlayerInfo[] players = _networkSession?.PlayerInfos;
            if (players != null)
            {
                for (int i = 0; i < players.Length; i++)
                {
                    if (players[i].PlayerId == playerId)
                        return players[i].PlayerName;
                }
            }

            return $"P{playerId + 1}";
        }

        private void HideToiletGhost()
        {
            if (toiletGhostOverlay != null)
                toiletGhostOverlay.SetActive(false);

            Action onHidden = _onToiletGhostHidden;
            _onToiletGhostHidden = null;
            onHidden?.Invoke();
        }

        private void OnClickCard(int instanceId) => _onCardClickedSubject.OnNext(instanceId);

        private void OnDestroy()
        {
            CancelInvoke(nameof(HideToiletGhost));
            Action onHidden = _onToiletGhostHidden;
            _onToiletGhostHidden = null;
            onHidden?.Invoke();
            _onCardClickedSubject.Dispose();
            _onCardDragUseSubject.Dispose();
        }
    }
}
