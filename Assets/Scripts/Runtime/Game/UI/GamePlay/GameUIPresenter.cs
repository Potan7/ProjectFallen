using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using FishNet;
using ObservableCollections;
using Runtime.Game.Board;
using Runtime.Game.Network;
using R3;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.UI.Player;
using Runtime.Shared;
using Runtime.Shared.Input;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.Game.UI.GamePlay
{
    public class GameUIPresenter : IAsyncStartable, IDisposable
    {
        private readonly GameUIView _view;
        private readonly GameMenuView _menuView;
        private readonly DraftWindowView _draftWindow;
        private readonly GameResultView _resultView;
        private readonly GameUIState _state;
        private readonly NetworkGameManager _networkGameManager;
        private readonly ICardDatabase _cardDatabase;
        private readonly CardFlowService _cardFlowService;
        private readonly LocalPlayerContext _localPlayerContext;
        private readonly ClientPlayerHandStore _playerHandStore;
        private readonly PlayerProfileContainerView _playerProfileContainer;
        private readonly NetworkSession _networkSession;
        private readonly InputSystemManager _inputSystem;
        private readonly CardUseVisualPresenter _cardVisualPresenter;

        private readonly List<HandCard> _previousHand = new();
        private readonly Dictionary<int, HandCard> _previousCardsByInstanceId = new();
        private readonly Dictionary<int, HandCard> _currentCardsByInstanceId = new();
        private readonly List<CardData> _draftCandidates = new();

        private bool _diceRolled;
        private bool _localResponseSubmitted;
        private bool _draftSelectionSubmitted;
        private bool _menuOpenRequested;
        
        // R3 구독 취소용
        private DisposableBag _disposableBag = new();
        private CancellationTokenSource _presenterCts;
        private CancellationTokenSource _responseCountdownCts;

        public GameUIPresenter(
            GameUIView view,
            GameMenuView menuView,
            DraftWindowView draftWindow,
            GameResultView resultView,
            GameUIState state, 
            NetworkGameManager networkGameManager, 
            ICardDatabase cardDatabase,
            CardFlowService cardFlowService,
            LocalPlayerContext localPlayerContext,
            ClientPlayerHandStore playerHandStore,
            PlayerProfileContainerView playerProfileContainer,
            NetworkSession networkSession,
            InputSystemManager inputSystem,
            CardUseVisualPresenter cardVisualPresenter)
        {
            _view = view;
            _menuView = menuView;
            _draftWindow = draftWindow;
            _resultView = resultView;
            _state = state;
            _networkGameManager = networkGameManager;
            _cardDatabase = cardDatabase;
            _cardFlowService = cardFlowService;
            _localPlayerContext = localPlayerContext;
            _playerHandStore = playerHandStore;
            _playerProfileContainer = playerProfileContainer;
            _networkSession = networkSession;
            _inputSystem = inputSystem;
            _cardVisualPresenter = cardVisualPresenter;
        }

        private async UniTask PresentTileAsync(BoardSlotAnnouncement announcement)
        {
            await _cardVisualPresenter.PresentTileAsync(announcement, _presenterCts.Token);
            _networkGameManager.CmdNotifyMovementComplete(announcement.PresentationId);
        }

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            _presenterCts = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            _view.ConfigureCardDetails(_draftWindow);

            await UniTask.WaitUntil(this, (t) => t._networkGameManager.IsClientInitialized, 
                cancellationToken: cancellation);

            _networkGameManager.MenuOpenApproved += HandleMenuOpenApproved;
            
            // Model(상태)의 변화를 감지하여 View를 갱신하도록 R3 바인딩
            _state.CurrentTurnPlayerId
                .Subscribe(this, (id, p) =>
                {
                    p._diceRolled = false;
                    p.RefreshHandCardFilter();
                    p.RefreshRollDiceAvailability();
                })
                .AddTo(ref _disposableBag);

            _state.ActionCardLimitReached
                .Subscribe(this, (_, presenter) =>
                {
                    presenter.RefreshHandCardFilter();
                    presenter.RefreshTurnGuide();
                })
                .AddTo(ref _disposableBag);

            _state.TurnPhase
                .Subscribe(this, (_, presenter) => presenter.RefreshRollDiceAvailability())
                .AddTo(ref _disposableBag);

            _state.OnCardChainResolved
                .Subscribe(_view.CardUseWindow, (result, window) =>
                    window.ShowServerResult(result.CardPlayId, result.Result))
                .AddTo(ref _disposableBag);
            
            _state.OnToiletGhostTriggered
                .Subscribe(this, (_, presenter) =>
                    presenter.HandleToiletGhostTriggered())
                .AddTo(ref _disposableBag);

            _inputSystem.OnMenuPressed
                .Where(this, (_, presenter) =>
                    presenter._state.WinnerPlayerId.CurrentValue < 0)
                .Subscribe(this, (_, presenter) =>
                {
                    if (presenter._menuView.TryCloseEncyclopedia() || presenter._menuView.TryCloseSettings()) return;
                    if (presenter._menuView.IsOpen)
                    {
                        presenter._menuView.Close();
                        return;
                    }

                    if (!presenter._menuOpenRequested)
                        presenter._menuOpenRequested =
                            presenter._networkGameManager.RequestMenuOpen();
                })
                .AddTo(ref _disposableBag);

            _state.OnCardUseAnnounced
                .Subscribe(this, (announcement, presenter) =>
                {
                    if (announcement.WaitsForCounter)
                    {
                        presenter._localResponseSubmitted = false;
                        presenter.StartResponseCountdown(
                            announcement.ResponseTimeoutSeconds);
                    }
                    else
                    {
                        presenter.StopResponseCountdown(notifyReset: true);
                    }
                    presenter.RefreshHandCardFilter();
                    presenter._cardVisualPresenter.Present(announcement);
                    presenter.RefreshTurnGuide();
                })
                .AddTo(ref _disposableBag);

            _state.OnCardUseResolved
                .Subscribe(this, (cardPlayId, presenter) =>
                {
                    presenter._localResponseSubmitted = false;
                    presenter.StopResponseCountdown(notifyReset: true);
                    presenter.RefreshHandCardFilter();
                    presenter._cardVisualPresenter.Resolve(cardPlayId);
                    presenter.RefreshRollDiceAvailability();
                })
                .AddTo(ref _disposableBag);

            _state.OnGameLogAdded
                .Subscribe(_view.GameLogWindow, (message, window) => window.Append(message))
                .AddTo(ref _disposableBag);

            _state.OnBoardSlotTriggered
                .Subscribe(this, (announcement, presenter) =>
                    presenter.PresentTileAsync(announcement).Forget())
                .AddTo(ref _disposableBag);

            _state.OnDraftStarted
                .Subscribe(this, (offer, presenter) =>
                {
                    presenter._diceRolled = false;
                    presenter._draftSelectionSubmitted = false;
                    presenter._draftCandidates.Clear();
                    for (int i = 0; i < offer.CandidateNamespaceIds.Length; i++)
                    {
                        if (presenter._cardDatabase.TryGetCardData(
                                offer.CandidateNamespaceIds[i],
                                out CardData card))
                        {
                            presenter._draftCandidates.Add(card);
                        }
                    }

                    presenter._view.DisableGameInput();
                    presenter._draftWindow.Show(presenter._draftCandidates);
                    presenter.RefreshTurnGuide();
                })
                .AddTo(ref _disposableBag);

            _state.OnDraftCompleted
                .Subscribe(this, (_, presenter) =>
                {
                    presenter._diceRolled = false;
                    presenter._draftSelectionSubmitted = false;
                    presenter._draftWindow.Hide(preserveSelection: true);
                    presenter.RefreshRollDiceAvailability();
                })
                .AddTo(ref _disposableBag);

            _draftWindow.OnOptionClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Subscribe(this, (optionIndex, presenter) =>
                    presenter.HandleDraftOptionClicked(optionIndex))
                .AddTo(ref _disposableBag);

            _view.CardUseWindow.OnNoResponseClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Subscribe(this, (_, presenter) => presenter.HandleNoCardResponse())
                .AddTo(ref _disposableBag);

            _cardVisualPresenter.OnPresentationCompleted
                .Subscribe(this, (_, presenter) => presenter.RefreshRollDiceAvailability())
                .AddTo(ref _disposableBag);

            _state.WinnerPlayerId
                .Where(winnerPlayerId => winnerPlayerId >= 0)
                .Subscribe(this, (winnerPlayerId, presenter) =>
                {
                    presenter._diceRolled = true;
                    presenter._presenterCts?.Cancel();
                    presenter._view.DisableGameInput();
                    presenter.RefreshTurnGuide();
                    presenter._resultView.Show(
                        winnerPlayerId == presenter._localPlayerContext.CurrentPlayerId,
                        presenter._networkGameManager.IsLocalHost,
                        winnerPlayerId,
                        presenter._networkSession.PlayerInfos,
                        presenter._state.PlayerStatistics);
                })
                .AddTo(ref _disposableBag);

            _localPlayerContext.ActivePlayerId
                .Where(playerId => playerId >= 0)
                .Subscribe(this, (playerId, presenter) =>
                    presenter.ApplyActivePlayer(playerId))
                .AddTo(ref _disposableBag);

            _playerHandStore.HandChanged
                .Subscribe(this, (change, presenter) =>
                    presenter.OnPlayerHandChanged(change.PlayerId, change.TransferPlayerId))
                .AddTo(ref _disposableBag);
            
            // View의 이벤트를 감지하여 서버(Model)에 신호 전달
            _view.OnRollDiceClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Where(this, (_, presenter) =>
                    !presenter._diceRolled &&
                    presenter._localPlayerContext.CurrentPlayerId >= 0 &&
                    presenter._localPlayerContext.CurrentPlayerId == presenter._state.CurrentTurnPlayerId.CurrentValue &&
                    !presenter._cardVisualPresenter.IsPresentationActive &&
                    !presenter._state.PendingCardUse.HasValue &&
                    !presenter._state.PendingDraft.HasValue &&
                    presenter._state.WinnerPlayerId.CurrentValue < 0)
                .Subscribe(this, (_, p) =>
                {
                    p._networkGameManager.RequestRollDiceFromLocalPlayer();
                    p._diceRolled = true;
                    p.RefreshRollDiceAvailability();
                })
                .AddTo(ref _disposableBag);

            _view.OnCardClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Where(this, (_, presenter) =>
                    (!presenter._diceRolled || presenter._state.PendingCardUse.HasValue) &&
                    !presenter._state.PendingDraft.HasValue &&
                    presenter._state.WinnerPlayerId.CurrentValue < 0)
                .Subscribe(this, (id, presenter) => presenter.HandleCardClicked(id))
                .AddTo(ref _disposableBag);

            _view.OnCardDragUse
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Where(this, (_, presenter) =>
                    (!presenter._diceRolled || presenter._state.PendingCardUse.HasValue) &&
                    !presenter._state.PendingDraft.HasValue &&
                    presenter._state.WinnerPlayerId.CurrentValue < 0)
                .Subscribe(this, (request, presenter) => presenter.HandleCardDragged(request))
                .AddTo(ref _disposableBag);

            _resultView.OnReturnToLobbyClicked
                .ThrottleFirst(TimeSpan.FromSeconds(1))
                .Subscribe(this, (_, presenter) =>
                    presenter._networkGameManager.RequestReturnToLobby())
                .AddTo(ref _disposableBag);

            _resultView.OnLeaveRoomClicked
                .ThrottleFirst(TimeSpan.FromSeconds(1))
                .Subscribe(this, (_, presenter) =>
                    presenter._networkGameManager.LeaveRoom())
                .AddTo(ref _disposableBag);

            _menuView.OnLeaveGameClicked
                .ThrottleFirst(TimeSpan.FromSeconds(1))
                .Subscribe(this, (_, presenter) =>
                    presenter._networkGameManager.LeaveRoom())
                .AddTo(ref _disposableBag);
            
        }

        public void Dispose()
        {
            _networkGameManager.MenuOpenApproved -= HandleMenuOpenApproved;
            _inputSystem.SetInputEnabled(true);
            _disposableBag.Dispose();
            _cardVisualPresenter.Dispose();
            StopResponseCountdown(notifyReset: false);
            _presenterCts?.Cancel();
            _presenterCts?.Dispose();
            _presenterCts = null;
        }

        private void HandleMenuOpenApproved()
        {
            _menuOpenRequested = false;
            _menuView.Open(_networkSession.PlayerInfos);
        }

        private void HandleToiletGhostTriggered()
        {
            _menuOpenRequested = false;
            _inputSystem.SetInputEnabled(false);
            _view.ShowToiletGhost(() => _inputSystem.SetInputEnabled(true));
        }

        private void StartResponseCountdown(float timeoutSeconds)
        {
            StopResponseCountdown(notifyReset: false);
            _responseCountdownCts = CancellationTokenSource.CreateLinkedTokenSource(
                _presenterCts.Token);
            RunResponseCountdownAsync(
                    timeoutSeconds,
                    _responseCountdownCts.Token)
                .Forget();
        }

        private void StopResponseCountdown(bool notifyReset)
        {
            _responseCountdownCts?.Cancel();
            _responseCountdownCts?.Dispose();
            _responseCountdownCts = null;

            if (notifyReset)
                _view.CardUseWindow.UpdateNoResponseButtonText(0);
        }

        private void RefreshHandCardFilter()
        {
            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (_state.PendingCardUse is { } pending)
            {
                _view.SetHandCardFilter(instanceId =>
                    _cardFlowService.ClientCanUseCounter(
                        instanceId,
                        localPlayerId,
                        pending));
                return;
            }

            _view.SetHandCardFilter(instanceId =>
                _cardFlowService.ClientCanUseTurnCard(instanceId, localPlayerId));
        }

        private async UniTaskVoid RunResponseCountdownAsync(
            float timeoutSeconds,
            CancellationToken cancellationToken)
        {
            int remainingSeconds = (int)Math.Ceiling(timeoutSeconds);

            try
            {
                while (remainingSeconds >= 0)
                {
                    _view.CardUseWindow.UpdateNoResponseButtonText(remainingSeconds);
                    if (remainingSeconds == 0)
                        return;

                    // UI 표시는 서버 타임아웃과 동일하게 게임 배속의 영향을 받지 않습니다.
                    await UniTask.Delay(
                        TimeSpan.FromSeconds(1),
                        ignoreTimeScale: true,
                        cancellationToken: cancellationToken);
                    if (!_networkSession.IsWaitingForReconnect) remainingSeconds--;
                }
            }
            catch (OperationCanceledException)
            {
                // 새 카운터 창이나 카드 해결 신호가 기존 카운트다운을 교체합니다.
            }
        }

        private void HandleCardClicked(int cardInstanceId)
        {
            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (_state.PendingCardUse is { } pending)
            {
                if (!_localResponseSubmitted &&
                    _cardFlowService.ClientCanUseCounter(
                        cardInstanceId,
                        localPlayerId,
                        pending))
                {
                    _localResponseSubmitted = true;
                    HandleCounterClickedAsync(
                            cardInstanceId,
                            localPlayerId,
                            pending,
                            _presenterCts.Token)
                        .Forget();
                }

                // 대응 창이 열려 있는 동안 일반 카드는 사용할 수 없습니다.
                return;
            }

            if (localPlayerId != _state.CurrentTurnPlayerId.CurrentValue)
            {
                return;
            }

            HandleCardClickedAsync(cardInstanceId, localPlayerId, _presenterCts.Token).Forget();
        }

        private void HandleCardDragged(CardDragUseRequest request)
        {
            if (!request.HasDirectSelection)
            {
                HandleCardClicked(request.CardInstanceId);
                return;
            }

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            CardUseSelection selection = request.Selection.IsValid
                ? request.Selection
                : new CardUseSelection(localPlayerId);

            if (_state.PendingCardUse is { } pending)
            {
                if (_localResponseSubmitted ||
                    !_cardFlowService.ClientCanUseCounter(
                        request.CardInstanceId,
                        localPlayerId,
                        pending))
                {
                    return;
                }

                _localResponseSubmitted = true;
                RefreshTurnGuide();
                _cardVisualPresenter.SetPendingLocalCardInstance(request.CardInstanceId);
                _networkGameManager.RequestUseCounterFromLocalPlayer(
                    request.CardInstanceId,
                    pending.CardPlayId,
                    pending.EntryId,
                    selection);
                return;
            }

            if (localPlayerId != _state.CurrentTurnPlayerId.CurrentValue)
                return;

            _cardVisualPresenter.SetPendingLocalCardInstance(request.CardInstanceId);
            _networkGameManager.RequestUseCardFromLocalPlayer(
                request.CardInstanceId,
                selection);
        }

        private void HandleDraftOptionClicked(int optionIndex)
        {
            if (_draftSelectionSubmitted ||
                _state.PendingDraft is not { } draft ||
                optionIndex < 0 ||
                optionIndex >= draft.CandidateNamespaceIds.Length)
            {
                return;
            }

            _draftSelectionSubmitted = true;
            _draftWindow.CaptureSelection(optionIndex);
            RefreshTurnGuide();
            _networkGameManager.RequestDraftSelection(
                draft.DraftId,
                optionIndex);
        }

        private void HandleNoCardResponse()
        {
            if (_state.PendingCardUse is not { } pending ||
                !pending.CanLocalRespond ||
                _localResponseSubmitted)
            {
                return;
            }

            // 같은 클라이언트에서 중복 패스 요청을 보내지 않도록 즉시 버튼을 잠급니다.
            _localResponseSubmitted = true;
            _view.CardUseWindow.MarkNoResponse();
            RefreshTurnGuide();
            _networkGameManager.RequestNoCardResponseFromLocalPlayer(
                pending.CardPlayId,
                pending.EntryId);
        }

        private async UniTaskVoid HandleCounterClickedAsync(
            int cardInstanceId,
            int localPlayerId,
            CardUseAnnouncement pending,
            CancellationToken cancellationToken)
        {
            CardUseSelection selection =
                await _cardFlowService.ClientPrepareCounterTargetAsync(
                    cardInstanceId,
                    localPlayerId,
                    cancellationToken);
            if (!selection.IsValid)
            {
                _localResponseSubmitted = false;
                RefreshTurnGuide();
                return;
            }

            RefreshTurnGuide();
            _cardVisualPresenter.SetPendingLocalCardInstance(cardInstanceId);
            _networkGameManager.RequestUseCounterFromLocalPlayer(
                cardInstanceId,
                pending.CardPlayId,
                pending.EntryId,
                selection);
        }

        private async UniTaskVoid HandleCardClickedAsync(int cardInstanceId, int localPlayerId, CancellationToken cancellationToken)
        {
            CardUseSelection selection = await _cardFlowService.ClientPrepareTargetAsync(
                cardInstanceId,
                localPlayerId,
                cancellationToken);
            if (selection.IsValid)
            {
                _cardVisualPresenter.SetPendingLocalCardInstance(cardInstanceId);
                _networkGameManager.RequestUseCardFromLocalPlayer(cardInstanceId, selection);
            }
        }

        private void ApplyActivePlayer(int playerId)
        {
            _view.SetPlayerId(playerId);
            RefreshHandCardFilter();
            RefreshRollDiceAvailability();

            // InstanceId 충돌과 이전 손패 연출 잔류를 막기 위해 전환 시 즉시 비웁니다.
            _view.ClearHandCards();
            _previousHand.Clear();
            if (_playerHandStore.TryGetHand(
                    playerId,
                    out IReadOnlyList<HandCard> hand))
            {
                RefreshHandDiff(hand);
            }
        }

        private void RefreshRollDiceAvailability()
        {
            RefreshTurnGuide();
            _view.UpdateCurrentPlayer(_state.CurrentTurnPlayerId.CurrentValue);
            if (_diceRolled ||
                _cardVisualPresenter.IsPresentationActive ||
                _state.PendingCardUse.HasValue ||
                _state.PendingDraft.HasValue ||
                _state.TurnPhase.CurrentValue != GameTurnPhase.Action ||
                _state.WinnerPlayerId.CurrentValue >= 0)
            {
                _view.DisableGameInput();
            }
        }

        private void RefreshTurnGuide()
        {
            int turnPlayer = _state.CurrentTurnPlayerId.CurrentValue;
            bool isMyTurn = turnPlayer >= 0 && turnPlayer == _localPlayerContext.CurrentPlayerId;
            var phase = _state.TurnPhase.CurrentValue;
            string instruction;
            if (_state.WinnerPlayerId.CurrentValue >= 0)
                instruction = "게임이 종료되었습니다. 결과를 확인하세요.";
            else if (_state.PendingCardUse is { } pending)
                instruction = pending.CanLocalRespond && !_localResponseSubmitted
                    ? "카운터 카드를 사용하거나 ‘대응하지 않기’를 누르세요."
                    : "다른 플레이어의 대응을 기다리고 있습니다.";
            else if (_state.PendingDraft.HasValue)
                instruction = _draftSelectionSubmitted ? "카드 선택을 전달하고 있습니다." : "가져올 카드 한 장을 선택하세요.";
            else if (_cardVisualPresenter.IsPresentationActive)
                instruction = "카드·타일 효과를 확인하세요.";
            else if (turnPlayer < 0)
                instruction = "플레이어와 게임 시작을 기다리고 있습니다.";
            else if (phase == GameTurnPhase.CardSelection)
                instruction = isMyTurn ? "턴 시작 효과와 카드 선택을 준비하고 있습니다." : "턴 플레이어의 카드 선택을 기다리고 있습니다.";
            else if (phase == GameTurnPhase.Dice || _diceRolled)
                instruction = "주사위와 이동·효과 처리를 기다려 주세요.";
            else if (phase == GameTurnPhase.Movement)
                instruction = "이동과 도착 칸의 효과를 처리하고 있습니다.";
            else
                instruction = !isMyTurn ? "턴 플레이어가 행동 중입니다. 상대의 카드에 대응할 수 있습니다."
                    : _state.ActionCardLimitReached.CurrentValue
                        ? "행동 카드를 사용했습니다. 주사위를 굴려 이동하세요."
                        : "사용할 카드를 선택하거나 주사위를 굴려 이동하세요.";
            _view.ShowTurnGuide(turnPlayer, phase, instruction);
        }

        private void OnPlayerHandChanged(int playerId, int transferPlayerId)
        {
            if (playerId != _localPlayerContext.CurrentPlayerId)
                return;

            if (_playerHandStore.TryGetHand(
                    playerId,
                    out IReadOnlyList<HandCard> hand))
            {
                RefreshHandDiff(hand, transferPlayerId);
            }
        }

        private void RefreshHandDiff(IReadOnlyList<HandCard> hand, int transferPlayerId = -1)
        {
            RectTransform transferProfile = null;
            if (transferPlayerId >= 0 &&
                _playerProfileContainer.TryGetPlayerProfile(transferPlayerId, out PlayerProfileView profile))
                transferProfile = profile.CardTransferAnchor;
            BuildCardsByInstanceId(_previousHand, _previousCardsByInstanceId);
            BuildCardsByInstanceId(hand, _currentCardsByInstanceId);
            
            foreach (var (id, handCard) in _currentCardsByInstanceId)
            {
                if (_previousCardsByInstanceId.ContainsKey(id))
                    continue;

                CardData card = _cardDatabase.GetCardData(handCard.NamespaceId);
                if (card != null)
                    _view.AddHandCard(handCard, card,
                        transferProfile != null ? null : _draftWindow.TakeDrawOrigin(handCard.NamespaceId),
                        transferProfile);
            }

            foreach (var pair in _previousCardsByInstanceId)
            {
                if (_currentCardsByInstanceId.ContainsKey(pair.Key))
                    continue;

                _view.RemoveHandCard(pair.Key, transferProfile);
            }

            _previousHand.Clear();
            for (int i = 0; i < hand.Count; i++)
                _previousHand.Add(hand[i]);
        }

        private static void BuildCardsByInstanceId(
            IReadOnlyList<HandCard> source,
            Dictionary<int, HandCard> target)
        {
            target.Clear();

            for (int i = 0; i < source.Count; i++)
            {
                HandCard handCard = source[i];
                target[handCard.InstanceId] = handCard;
            }
        }
    }
}
