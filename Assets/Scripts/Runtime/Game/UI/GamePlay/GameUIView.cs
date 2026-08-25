using System;
using Cysharp.Text;
using R3;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    // 데이터를 UI에 업데이트하는 클래스
    public class GameUIView : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI playerIdText;
        [SerializeField] private TextMeshProUGUI currentPlayerIdText;
        [SerializeField] private TextMeshProUGUI diceResultText;
        [SerializeField] private Button rollDiceButton;
        [SerializeField] private CardUseWindowView cardUseWindow;
        [SerializeField] private GameLogWindowView gameLogWindow;

        [Header("Toilet Ghost")]
        [SerializeField] private GameObject toiletGhostOverlay;
        [SerializeField] private AudioSource toiletGhostAudio;

        [Header("Card")]
        [SerializeField] private HandCardContainerView handCards;
        [SerializeField] private CardDetailView cardDetailView;

        private Action<int> _cachedCardClickHandler;
        private Action _onToiletGhostHidden;

        // public event Action OnRollDiceClicked;
        public Observable<Unit> OnRollDiceClicked => rollDiceButton.onClick.AsObservable();
        private readonly Subject<int> _onCardClickedSubject = new Subject<int>();
        public Observable<int> OnCardClicked => _onCardClickedSubject.AsObservable();
        private readonly Subject<CardDragUseRequest> _onCardDragUseSubject = new();
        public Observable<CardDragUseRequest> OnCardDragUse => _onCardDragUseSubject;
        
        private int _playerId;
        public CardUseWindowView CardUseWindow => cardUseWindow;
        public GameLogWindowView GameLogWindow => gameLogWindow;
        
        private void Awake()
        {
            _cachedCardClickHandler = OnClickCard;
            handCards.SetDragUseCallback(_onCardDragUseSubject.OnNext);
            if (toiletGhostOverlay != null)
                toiletGhostOverlay.SetActive(false);

        }

        public void ShowToiletGhost(Action onHidden)
        {
            _onToiletGhostHidden = onHidden;
            if (toiletGhostOverlay != null)
            {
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

        private void HideToiletGhost()
        {
            if (toiletGhostOverlay != null)
                toiletGhostOverlay.SetActive(false);

            Action onHidden = _onToiletGhostHidden;
            _onToiletGhostHidden = null;
            onHidden?.Invoke();
        }

        public void UpdateCurrentPlayer(int playerId)
        {
            currentPlayerIdText.SetText(ZString.Format("Current Player: {0}", playerId));

            bool isPlayerTurn = playerId == _playerId;
            rollDiceButton.interactable = isPlayerTurn;
        }

        public void UpdateDiceResultText(int result)
        {
            diceResultText.SetText(ZString.Format("Dice: {0}", result));
        }

        public void DisableGameInput()
        {
            rollDiceButton.interactable = false;
        }

        public void SetPlayerId(int playerId)
        {
            _playerId = playerId;
            playerIdText.SetText(ZString.Format("Player ID: {0}", playerId));
        }

        public void AddHandCard(HandCard handCard, CardData card)
        {
            handCards.Add(handCard, card, null);
        }

        public void RemoveHandCard(int instanceId)
        {
            handCards.Remove(instanceId);
        }

        public void ClearHandCards()
        {
            handCards.ClearImmediate();
        }

        public void SetHandCardFilter(Predicate<int> usabilityFilter)
        {
            handCards.SetUsabilityFilter(usabilityFilter);
        }

        public void ShowAllHandCards()
        {
            handCards.ShowAll();
        }

        public bool TryTakeHandCardTransform(
            int instanceId,
            out RectTransform cardTransform)
        {
            return handCards.TryTakeCardTransform(instanceId, out cardTransform);
        }

        public void ConfigureCardDetails(DraftWindowView draftWindow)
        {
            // 카드가 표시되는 위치와 관계없이 하나의 상세 패널을 공유합니다.
            handCards.SetDetailCallbacks(cardDetailView.Show, cardDetailView.Hide);
            cardUseWindow.SetDetailCallbacks(cardDetailView.Show, cardDetailView.Hide);
            draftWindow.SetDetailCallbacks(cardDetailView.Show, cardDetailView.Hide);
        }

        private void OnClickCard(int instanceId)
        {
            _onCardClickedSubject.OnNext(instanceId);
        }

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
