using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.Card.ResponseCore;
using Runtime.Game.UI.Player;
using UnityEngine;

namespace Runtime.Game.UI.GamePlay
{
    /// <summary>
    /// 카드 사용 및 함정 발동 시 월드 좌표 투영, 출발지/도착지 계산 및 연출 창(CardUseWindowView) 표시를 전담하는 프레젠터입니다.
    /// </summary>
    public class CardUseVisualPresenter : IDisposable
    {
        private static readonly CardData ConcealedAnnouncementCard = new()
        {
            namespaceId = "concealed",
            cardName = "???",
            cardDescription = "???",
            cardDetailedDescription = "???",
            cardLogDescription = "???",
            skipCounterResponse = true,
        };

        private readonly GameUIView _view;
        private readonly ICardDatabase _cardDatabase;
        private readonly LocalPlayerContext _localPlayerContext;
        private readonly PlayerProfileContainerView _playerProfileContainer;
        private readonly BoardGeneratorView _boardGenerator;
        private readonly GameUIState _state;

        private int _pendingLocalCardInstanceId;
        private readonly Subject<Unit> _onPresentationCompleted = new();
        private readonly IDisposable _disposable;

        public bool IsPresentationActive { get; private set; }
        public Observable<Unit> OnPresentationCompleted => _onPresentationCompleted.AsObservable();

        public CardUseVisualPresenter(
            GameUIView view,
            ICardDatabase cardDatabase,
            LocalPlayerContext localPlayerContext,
            PlayerProfileContainerView playerProfileContainer,
            BoardGeneratorView boardGenerator,
            GameUIState state)
        {
            _view = view;
            _cardDatabase = cardDatabase;
            _localPlayerContext = localPlayerContext;
            _playerProfileContainer = playerProfileContainer;
            _boardGenerator = boardGenerator;
            _state = state;

            _disposable = _view.CardUseWindow.OnPresentationCompleted
                .Subscribe(this, (_, presenter) =>
                {
                    presenter.IsPresentationActive = false;
                    presenter._onPresentationCompleted.OnNext(Unit.Default);
                });
        }

        public void SetPendingLocalCardInstance(int instanceId)
        {
            _pendingLocalCardInstanceId = instanceId;
        }

        public void Present(in CardUseAnnouncement announcement)
        {
            bool isFaceDown = string.IsNullOrEmpty(announcement.NamespaceId);
            CardData card = ConcealedAnnouncementCard;
            if (!isFaceDown && !_cardDatabase.TryGetCardData(announcement.NamespaceId, out card))
                return;

            IsPresentationActive = true;
            _view.DisableGameInput();

            bool isRootTrapTrigger =
                announcement.RootIsTrapTrigger &&
                announcement.EntryId == announcement.RootEntryId;
            int sourcePlayerId = isRootTrapTrigger
                ? announcement.RootSelection.PlayerId
                : announcement.PlayerId;
            _playerProfileContainer.TryGetPlayerProfile(
                sourcePlayerId,
                out PlayerProfileView sourceProfile);

            Transform sourceTransform = null;
            RectTransform handCardTransform = null;
            bool startsFromHand =
                !isRootTrapTrigger &&
                sourcePlayerId == _localPlayerContext.CurrentPlayerId &&
                _pendingLocalCardInstanceId > 0 &&
                _view.TryTakeHandCardTransform(
                    _pendingLocalCardInstanceId,
                    out handCardTransform);

            if (startsFromHand)
            {
                _pendingLocalCardInstanceId = 0;
                sourceTransform = handCardTransform;
            }

            if (isRootTrapTrigger)
            {
                if (card.trapDefinition?.binding is SelectedBoardTileTrapBinding &&
                    _state.PlayerPositions.TryGetValue(
                        announcement.RootSelection.PlayerId,
                        out int triggeredTileIndex) &&
                    _boardGenerator.TryGetTrapCardTransform(
                        announcement.RootSelection.PlayerId,
                        triggeredTileIndex,
                        out Transform triggeredTrapCardTransform))
                {
                    sourceTransform = triggeredTrapCardTransform;
                }
                else if (_playerProfileContainer.TryGetPlayerProfile(
                             announcement.PlayerId,
                             out PlayerProfileView trapOwnerProfile) &&
                         trapOwnerProfile.TryGetTrapCardTransform(
                             out Transform profileTrapCardTransform))
                {
                    sourceTransform = profileTrapCardTransform;
                }
            }

            if (sourceTransform == null && !startsFromHand)
            {
                sourceTransform = sourceProfile != null
                    ? sourceProfile.transform
                    : null;
            }

            Transform exitTarget = null;
            bool isTrapPlacement = !isRootTrapTrigger &&
                (card.cardType == CardType.Trap ||
                 isFaceDown && announcement.IsConcealed);

            if (isTrapPlacement)
            {
                bool isBoardTrap =
                    card.trapDefinition?.binding is SelectedBoardTileTrapBinding ||
                    isFaceDown && announcement.Selection.TileIndex >= 0;

                if (isBoardTrap &&
                    _boardGenerator.TryGetTileTransform(
                        announcement.Selection.PlayerId,
                        announcement.Selection.TileIndex,
                        out Transform tileTransform))
                {
                    exitTarget = tileTransform.GetComponent<TileObject>()?.GetTrapPlacementTransform() ?? tileTransform;
                }
                else
                {
                    exitTarget = sourceProfile != null
                        ? sourceProfile.GetTrapPlacementTransform()
                        : null;
                }
            }

            Transform entranceWaypoint = null;
            for (int i = 0; i < (card.responseEffects?.Count ?? 0); i++)
            {
                if (card.responseEffects[i] is not RedirectCardResponseEffect ||
                    !_playerProfileContainer.TryGetPlayerProfile(
                        announcement.Selection.PlayerId,
                        out PlayerProfileView targetProfile))
                {
                    continue;
                }

                entranceWaypoint = targetProfile.transform;
                break;
            }

            _view.CardUseWindow.Show(
                announcement.CardPlayId,
                announcement.EntryId,
                announcement.PlayerId,
                card,
                isFaceDown,
                announcement.Selection,
                announcement.WaitsForCounter,
                announcement.CanLocalRespond,
                isRootTrapTrigger,
                sourceTransform,
                startsFromHand,
                exitTarget,
                entranceWaypoint);
        }

        public async UniTask PresentTileAsync(BoardSlotAnnouncement announcement, CancellationToken cancellationToken)
        {
            // 앞선 카드의 퇴장 연출을 끊지 않고 같은 창을 순서대로 사용합니다.
            await UniTask.WaitUntil(() => !IsPresentationActive, cancellationToken: cancellationToken);
            if (!_boardGenerator.TryGetTileTransform(
                    announcement.PlayerId, announcement.TileIndex, out Transform tile))
                throw new InvalidOperationException("Tile presentation source was not found.");

            IsPresentationActive = true;
            _view.DisableGameInput();
            Color color = tile.GetComponent<TileObject>()?.Slot?.DisplayColor ?? Color.gray;
            _view.CardUseWindow.ShowTileAnnouncement(announcement, tile, color);
            await UniTask.WaitUntil(() => !IsPresentationActive, cancellationToken: cancellationToken);
        }

        public void Resolve(int cardPlayId)
        {
            _view.CardUseWindow.Hide(cardPlayId);
        }

        public void Dispose()
        {
            _disposable?.Dispose();
            _onPresentationCompleted?.Dispose();
        }
    }
}
