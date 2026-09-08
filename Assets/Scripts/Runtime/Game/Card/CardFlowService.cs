using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Board;
using Runtime.Game.Card.ResponseCore;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Presentation;
using Runtime.Game.UI.GamePlay;
using UnityEngine;
using ZLinq;

namespace Runtime.Game.Card
{
    public class CardFlowService
    {
        private static readonly TimeSpan MinimumResponseTime = TimeSpan.FromSeconds(1);

        private readonly IGameFlowService _gameFlowService;
        private readonly ICardDatabase _cardDatabase;
        private readonly ICardEffectResolver _cardEffectResolver;
        private readonly IBoardService _boardService;
        private readonly TrapTriggerResolver _trapTriggerResolver;
        private readonly ITrapRegistry _trapRegistry;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly VictoryService _victoryService;
        private readonly BoardSlotResolver _boardSlotResolver;
        private readonly GameUIState _uiState;
        private readonly ClientPlayerHandStore _playerHandStore;
        private readonly UICardTargetSelector _uiTargetSelector;
        private readonly GameSessionSettings _sessionSettings;
        private readonly GameLogService _gameLogService;

        private sealed class PendingCardEntry
        {
            public int EntryId;
            public int PlayerId;
            public CardData Card;
            public CardUseSelection Selection;
            public int ResponseTargetEntryId;
            public bool IsTrapTrigger;
        }

        private readonly HashSet<int> _noResponseClientIds = new();
        private readonly List<PendingCardEntry> _pendingStack = new();
        private UniTaskCompletionSource<bool> _allResponsesTcs;
        private int _nextCardPlayId = 1;
        private int _nextEntryId = 1;
        private bool _actionCardUsedThisTurn;
        private bool _actionCardLimitDisabledThisTurn;
        private int _pendingCardPlayId;
        private int _pendingEntryId;
        private int _requiredClientCount;
        private int _expectedResponseCount;
        private double _responseWindowOpenedAt;
        private bool _pendingWaitsForCounter;
        private bool _pendingCounterAccepted;
        private bool _isResolvingCardUse;

        public bool IsCardUsePending => _isResolvingCardUse || _pendingCardPlayId > 0;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public int DebugPendingCardPlayId => _pendingCardPlayId;
        public int DebugPendingEntryId => _pendingEntryId;
#endif

        public CardFlowService(
            IGameFlowService gameFlowService,
            ICardDatabase cardDatabase,
            ICardEffectResolver cardEffectResolver,
            IBoardService boardService,
            TrapTriggerResolver trapTriggerResolver,
            ITrapRegistry trapRegistry,
            NetworkPlayerRegistry playerRegistry,
            IMovementPresentationDispatcher movementDispatcher,
            VictoryService victoryService,
            BoardSlotResolver boardSlotResolver,
            GameUIState uiState,
            ClientPlayerHandStore playerHandStore,
            UICardTargetSelector uiTargetSelector,
            GameSessionSettings sessionSettings,
            GameLogService gameLogService)
        {
            _gameFlowService = gameFlowService;
            _cardDatabase = cardDatabase;
            _cardEffectResolver = cardEffectResolver;
            _boardService = boardService;
            _trapTriggerResolver = trapTriggerResolver;
            _trapRegistry = trapRegistry;
            _playerRegistry = playerRegistry;
            _movementDispatcher = movementDispatcher;
            _victoryService = victoryService;
            _boardSlotResolver = boardSlotResolver;
            _uiState = uiState;
            _playerHandStore = playerHandStore;
            _uiTargetSelector = uiTargetSelector;
            _sessionSettings = sessionSettings;
            _gameLogService = gameLogService;
        }

        public async UniTask<CardUseSelection> ClientPrepareTargetAsync(
            int handCardInstanceId,
            int localPlayerId,
            CancellationToken cancellationToken = default)
        {
            if (_uiState.CurrentTurnPlayerId.CurrentValue != localPlayerId)
            {
                Debug.LogWarning($"[CardFlowService] Player {localPlayerId} tried to prepare target for card {handCardInstanceId} but current turn player is {_uiState.CurrentTurnPlayerId.CurrentValue}.");
                return CardUseSelection.Invalid;
            }

            return await ClientPrepareSelectionAsync(
                handCardInstanceId,
                localPlayerId,
                cancellationToken);
        }

        public UniTask<CardUseSelection> ClientPrepareCounterTargetAsync(
            int handCardInstanceId,
            int localPlayerId,
            CancellationToken cancellationToken = default)
        {
            return ClientPrepareSelectionAsync(
                handCardInstanceId,
                localPlayerId,
                cancellationToken);
        }

        private async UniTask<CardUseSelection> ClientPrepareSelectionAsync(
            int handCardInstanceId,
            int localPlayerId,
            CancellationToken cancellationToken)
        {
            if (!_playerHandStore.TryGetHand(
                    localPlayerId,
                    out var hand))
            {
                Debug.LogWarning(
                    $"[CardFlowService] Local player {localPlayerId}'s hand is unavailable.");
                return CardUseSelection.Invalid;
            }

            HandCard handCard = default;
            bool found = false;
            foreach (var hc in hand)
            {
                if (hc.InstanceId == handCardInstanceId)
                {
                    handCard = hc;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Debug.LogWarning($"[CardFlowService] Hand card instance {handCardInstanceId} not found in local hand.");
                return CardUseSelection.Invalid;
            }

            if (!_cardDatabase.TryGetCardData(
                    handCard.NamespaceId,
                    out CardData cardData))
            {
                Debug.LogError(
                    $"[CardFlowService] CardData for Card ID " +
                    $"{handCard.NamespaceId} not found.");
                return CardUseSelection.Invalid;
            }

            CardTargetSelector.CardTargetSelectionMode selectionMode =
                cardData.targetSelector?.SelectionMode ?? CardTargetSelector.CardTargetSelectionMode.Self;

            try
            {
                if (selectionMode == CardTargetSelector.CardTargetSelectionMode.Self)
                    return new CardUseSelection(localPlayerId);

                if (selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectNumber)
                {
                    int number = await _uiTargetSelector.SelectNumberAsync(
                        1,
                        6,
                        cancellationToken);
                    return new CardUseSelection(localPlayerId, number);
                }

                if (selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile)
                {
                    // 타일 자체가 대상 플레이어 라인과 인덱스를 모두 가지고 있습니다.
                    BoardTileSelection tileSelection =
                        await _uiTargetSelector.SelectTileAsync(cancellationToken);
                    return new CardUseSelection(
                        tileSelection.PlayerId,
                        tileSelection.TileIndex);
                }

                int excludedPlayerId = -1;
                for (int i = 0; i < (cardData.useConditions?.Count ?? 0); i++)
                {
                    if (cardData.useConditions[i] is SelectedPlayerIsOtherCondition)
                    {
                        excludedPlayerId = localPlayerId;
                        break;
                    }
                }

                int targetPlayerId = await _uiTargetSelector.SelectAsync(
                    excludedPlayerId,
                    cancellationToken);
                return new CardUseSelection(targetPlayerId);
            }
            catch (System.OperationCanceledException)
            {
                Debug.Log("[CardFlowService] Card target selection was canceled.");
                return CardUseSelection.Invalid;
            }
        }

        public async UniTask<bool> ServerTryUseCardAsync(
            NetworkPlayer player,
            int handCardInstanceId,
            CardUseSelection selection,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (player == null || IsCardUsePending)
                return false;

            if (_gameFlowService.CurrentTurnPlayerId.CurrentValue != player.PlayerId)
                return false;

            if (!player.ServerTryGetHandCard(handCardInstanceId, out HandCard handCard))
                return false;

            if (!_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData card))
                return false;

            if (!ServerCanUseActionCard(card))
                return false;

            if (!IsSelectionValid(player.PlayerId, selection, card))
                return false;

            if (!_cardEffectResolver.CanPlayCard(player.PlayerId, selection, card))
                return false;

            if (!_cardDatabase.TryGetNetworkCardId(
                    handCard.NamespaceId,
                    out ulong networkCardId))
            {
                return false;
            }

            int cardPlayId = NextCardPlayId();
            _isResolvingCardUse = true;

            bool announcementConcealed = card.concealUseAnnouncement;
            bool waitsForCounter = !card.skipCounterResponse;
            var rootEntry = new PendingCardEntry
            {
                EntryId = NextEntryId(),
                PlayerId = player.PlayerId,
                Card = card,
                Selection = selection,
                ResponseTargetEntryId = -1,
            };
            BeginPendingCardUse(
                cardPlayId,
                rootEntry,
                requiredClientCount,
                waitsForCounter);
            _gameLogService.Begin(
                cardPlayId,
                rootEntry.EntryId,
                rootEntry.PlayerId,
                rootEntry.Card,
                rootEntry.Selection,
                isTrapTrigger: false);
            if (waitsForCounter)
                RegisterServerKnownNoResponses();

            bool announcementClosed = false;
            try
            {
                gameStateBroadcaster.BroadcastCardUseStarted(
                    cardPlayId,
                    rootEntry.EntryId,
                    player.PlayerId,
                    networkCardId,
                    announcementConcealed,
                    waitsForCounter,
                    selection,
                    rootEntry.EntryId,
                    player.PlayerId,
                    networkCardId,
                    announcementConcealed,
                    selection,
                    rootIsTrapTrigger: false,
                    (float)_sessionSettings.CardResponseTimeout.TotalSeconds);

                await WaitForCardResponsesAsync();

                // 모든 대응이 끝난 뒤 기존 카드 효과 실행 흐름을 그대로 시작합니다.
                gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);
                announcementClosed = true;

                CardResponseResolution responseResolution = ResolveResponseStack();
                bool rootCancelled = responseResolution.IsCancelled(rootEntry.EntryId);
                CardUseSelection resolvedSelection =
                    responseResolution.GetSelection(rootEntry.EntryId);
                EndPendingCardUse();

                // 대상 변경도 서버에서 원본 카드의 대상 규칙을 다시 검증합니다.
                if (!rootCancelled &&
                    !IsSelectionValid(player.PlayerId, resolvedSelection, card))
                {
                    Debug.LogError(
                        $"[CardFlowService] Counter chain produced an invalid target for {card.namespaceId}.");
                    return false;
                }

                if (!player.ServerTryRemoveCardByInstanceId(
                        handCardInstanceId,
                        out string removedNamespaceId))
                {
                    return false;
                }

                if (!string.Equals(
                        removedNamespaceId,
                        handCard.NamespaceId,
                        StringComparison.Ordinal))
                {
                    return false;
                }

                if (card.cardType == CardType.Normal &&
                    card.actionCardLimitBehavior == ActionCardLimitBehavior.Consume)
                {
                    _actionCardUsedThisTurn = true;
                    gameStateBroadcaster.BroadcastActionCardLimitReached(true);
                }

                _gameLogService.BroadcastResolved(
                    cardPlayId,
                    responseResolution,
                    gameStateBroadcaster);

                if (rootCancelled)
                    return true;

                CardResolutionResult result = await _cardEffectResolver.PlayCardAsync(
                    player.PlayerId,
                    resolvedSelection,
                    card);

                if (!result.Succeeded)
                    return false;

                if (card.actionCardLimitBehavior == ActionCardLimitBehavior.DisableForTurn)
                {
                    _actionCardLimitDisabledThisTurn = true;
                    gameStateBroadcaster.BroadcastActionCardLimitReached(false);
                }

                await _trapTriggerResolver.ResolveMovementCheckpointsAsync(
                    result.Output,
                    (trap, subjectPlayerId) => ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameStateBroadcaster),
                    movement => _movementDispatcher.DispatchAsync(
                        movement,
                        requiredClientCount,
                        movementBroadcaster),
                    movement => _boardSlotResolver.Resolve(movement, result.Output));

                await _trapTriggerResolver.ResolveDiscardCheckpointsAsync(
                    result.Output,
                    (trap, subjectPlayerId) => ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameStateBroadcaster));

                // 카드와 연쇄 함정까지 반영된 최종 서버 위치로 승리를 판정합니다.
                bool gameEnded = _victoryService.TryResolve(
                    result.Output,
                    out int winnerPlayerId);

                for (int i = 0; i < result.Output.ArmedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapPlacement(result.Output.ArmedTraps[i]);

                // 말이 함정 칸에 도착한 연출이 끝난 뒤 인디케이터를 제거합니다.
                for (int i = 0; i < result.Output.ConsumedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapRemoval(result.Output.ConsumedTraps[i]);

                for (int i = 0; i < result.Output.GameLogs.Count; i++)
                    gameStateBroadcaster.BroadcastGameLog(result.Output.GameLogs[i]);

                if (gameEnded)
                    gameStateBroadcaster.BroadcastVictory(winnerPlayerId);

                return true;
            }
            finally
            {
                if (!announcementClosed)
                    gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);

                EndPendingCardUse();
                _gameLogService.Discard(cardPlayId);
                _isResolvingCardUse = false;
            }
        }

        public void ServerResetActionCardLimit()
        {
            _actionCardUsedThisTurn = false;
            _actionCardLimitDisabledThisTurn = false;
        }

        private bool ServerCanUseActionCard(CardData card)
        {
            if (card.cardType != CardType.Normal ||
                card.actionCardLimitBehavior != ActionCardLimitBehavior.Consume)
            {
                return true;
            }

            return !_actionCardUsedThisTurn || _actionCardLimitDisabledThisTurn;
        }

        public bool ClientCanUseTurnCard(int handCardInstanceId, int playerId)
        {
            if (!_playerHandStore.TryGetHand(playerId, out var hand))
                return false;

            for (int i = 0; i < hand.Count; i++)
            {
                HandCard handCard = hand[i];
                if (handCard.InstanceId != handCardInstanceId ||
                    !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData card))
                {
                    continue;
                }

                if (card.cardType == CardType.Counter)
                    return false;

                return card.cardType != CardType.Normal ||
                       card.actionCardLimitBehavior != ActionCardLimitBehavior.Consume ||
                       !_uiState.ActionCardLimitReached.CurrentValue;
            }

            return false;
        }

        public async UniTask<bool> ServerConfirmTrapActivationAsync(
            ArmedTrapInstance trap,
            int subjectPlayerId,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster)
        {
            if (trap?.SourceCard == null || gameStateBroadcaster == null)
                return true;

            if (_pendingCardPlayId > 0 ||
                !_cardDatabase.TryGetNetworkCardId(
                    trap.SourceCard.namespaceId,
                    out ulong networkCardId))
            {
                Debug.LogError("[CardFlowService] Trap response window could not be opened.");
                return true;
            }

            int cardPlayId = NextCardPlayId();
            var selection = new CardUseSelection(subjectPlayerId);
            var rootEntry = new PendingCardEntry
            {
                EntryId = NextEntryId(),
                PlayerId = trap.OwnerPlayerId,
                Card = trap.SourceCard,
                Selection = selection,
                ResponseTargetEntryId = -1,
                IsTrapTrigger = true,
            };

            // 설치 중에는 비공개여도, 발동 순간에는 모든 플레이어에게 정체를 공개합니다.
            bool announcementConcealed = false;
            bool waitsForCounter = !trap.SourceCard.skipCounterResponse;
            BeginPendingCardUse(
                cardPlayId,
                rootEntry,
                requiredClientCount,
                waitsForCounter);
            _gameLogService.Begin(
                cardPlayId,
                rootEntry.EntryId,
                rootEntry.PlayerId,
                rootEntry.Card,
                rootEntry.Selection,
                isTrapTrigger: true);
            if (waitsForCounter)
                RegisterServerKnownNoResponses();

            try
            {
                // 기존 카드 대응 전파를 재사용해 함정 카운터도 같은 UI와 RPC를 거칩니다.
                gameStateBroadcaster.BroadcastCardUseStarted(
                    cardPlayId,
                    rootEntry.EntryId,
                    trap.OwnerPlayerId,
                    networkCardId,
                    announcementConcealed,
                    waitsForCounter,
                    selection,
                    rootEntry.EntryId,
                    trap.OwnerPlayerId,
                    networkCardId,
                    announcementConcealed,
                    selection,
                    rootIsTrapTrigger: true,
                    (float)_sessionSettings.CardResponseTimeout.TotalSeconds);

                await WaitForCardResponsesAsync();
                CardResponseResolution resolution = ResolveResponseStack();
                _gameLogService.BroadcastResolved(
                    cardPlayId,
                    resolution,
                    gameStateBroadcaster);
                bool cancelled = resolution.IsCancelled(rootEntry.EntryId);
                if (cancelled && TryFindRootCanceller(
                        rootEntry.EntryId,
                        resolution,
                        out int neutralizerPlayerId))
                {
                    _trapRegistry.RecordNeutralized(
                        trap.OwnerPlayerId,
                        trap.SourceCard,
                        neutralizerPlayerId);
                }

                return !cancelled;
            }
            finally
            {
                gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);
                EndPendingCardUse();
                _gameLogService.Discard(cardPlayId);
            }
        }

        private bool TryFindRootCanceller(
            int rootEntryId,
            CardResponseResolution resolution,
            out int playerId)
        {
            for (int i = _pendingStack.Count - 1; i > 0; i--)
            {
                PendingCardEntry entry = _pendingStack[i];
                if (entry.ResponseTargetEntryId != rootEntryId ||
                    resolution.IsCancelled(entry.EntryId) ||
                    entry.Card?.responseEffects == null)
                {
                    continue;
                }

                for (int effectIndex = 0;
                     effectIndex < entry.Card.responseEffects.Count;
                     effectIndex++)
                {
                    if (entry.Card.responseEffects[effectIndex] is CancelCardResponseEffect)
                    {
                        playerId = entry.PlayerId;
                        return true;
                    }
                }
            }

            playerId = -1;
            return false;
        }

        public bool ClientCanUseCounter(
            int handCardInstanceId,
            int responderPlayerId,
            in CardUseAnnouncement announcement)
        {
            if (!_playerHandStore.TryGetHand(responderPlayerId, out var hand))
                return false;

            for (int i = 0; i < hand.Count; i++)
            {
                HandCard handCard = hand[i];
                if (handCard.InstanceId != handCardInstanceId ||
                    !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData counterCard))
                {
                    continue;
                }

                CardData currentCard = null;
                CardData rootCard = null;
                if ((!string.IsNullOrEmpty(announcement.NamespaceId) &&
                     !_cardDatabase.TryGetCardData(
                         announcement.NamespaceId,
                         out currentCard)) ||
                    (!string.IsNullOrEmpty(announcement.RootNamespaceId) &&
                     !_cardDatabase.TryGetCardData(
                         announcement.RootNamespaceId,
                         out rootCard)))
                {
                    continue;
                }

                return CardResponseRules.CanRespond(
                    counterCard,
                    new CardResponseContext(
                        responderPlayerId,
                        announcement.EntryId,
                        announcement.PlayerId,
                        currentCard,
                        announcement.Selection,
                        announcement.RootEntryId,
                        announcement.RootPlayerId,
                        rootCard,
                        announcement.RootSelection,
                        rootIsTrapTrigger: announcement.RootIsTrapTrigger),
                    announcement.IsConcealed,
                    announcement.RootIsConcealed);
            }

            return false;
        }

        public void ServerRegisterNoResponse(
            int cardPlayId,
            int entryId,
            int clientId)
        {
            if (!_pendingWaitsForCounter ||
                cardPlayId != _pendingCardPlayId ||
                entryId != _pendingEntryId ||
                !_noResponseClientIds.Add(clientId))
            {
                return;
            }

            if (_noResponseClientIds.Count >= _expectedResponseCount)
                _allResponsesTcs?.TrySetResult(true);
        }

        public bool ServerTryUseCounterCard(
            NetworkPlayer responder,
            int handCardInstanceId,
            int cardPlayId,
            int entryId,
            CardUseSelection counterSelection,
            INetworkGameStateBroadcaster gameStateBroadcaster)
        {
            PendingCardEntry currentEntry = GetCurrentEntry();
            PendingCardEntry rootEntry = GetRootEntry();
            if (responder == null ||
                currentEntry == null ||
                rootEntry == null ||
                !_pendingWaitsForCounter ||
                _pendingCounterAccepted ||
                cardPlayId != _pendingCardPlayId ||
                entryId != _pendingEntryId ||
                responder.PlayerId == currentEntry.PlayerId ||
                !responder.Owner.IsValid ||
                _noResponseClientIds.Contains(responder.Owner.ClientId) ||
                !responder.ServerTryGetHandCard(handCardInstanceId, out HandCard handCard) ||
                !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData counterCard))
            {
                return false;
            }

            CardResponseContext eligibilityContext =
                CreateResponseContext(responder.PlayerId);
            if (!CardResponseRules.CanRespond(
                    counterCard,
                    eligibilityContext,
                    currentEntry.Card.concealUseAnnouncement,
                    rootEntry.Card.concealUseAnnouncement) ||
                !IsSelectionValid(responder.PlayerId, counterSelection, counterCard) ||
                !_cardDatabase.TryGetNetworkCardId(
                    handCard.NamespaceId,
                    out ulong networkCardId) ||
                !_cardDatabase.TryGetNetworkCardId(
                    rootEntry.Card.namespaceId,
                    out ulong rootNetworkCardId))
            {
                return false;
            }

            // 현재 응답 창의 첫 요청만 새 스택 항목으로 승격합니다.
            _pendingCounterAccepted = true;
            if (!responder.ServerTryRemoveCardByInstanceId(
                    handCardInstanceId,
                    out string removedNamespaceId) ||
                !string.Equals(
                    removedNamespaceId,
                    handCard.NamespaceId,
                    StringComparison.Ordinal))
            {
                _pendingCounterAccepted = false;
                return false;
            }

            UniTaskCompletionSource<bool> previousWindow = _allResponsesTcs;
            var counterEntry = new PendingCardEntry
            {
                EntryId = NextEntryId(),
                PlayerId = responder.PlayerId,
                Card = counterCard,
                Selection = counterSelection,
                ResponseTargetEntryId = CardResponseRules.GetResponseTargetEntryId(
                    counterCard,
                    eligibilityContext),
            };
            _pendingStack.Add(counterEntry);
            _gameLogService.AddCounter(
                cardPlayId,
                counterEntry.EntryId,
                counterEntry.PlayerId,
                counterEntry.Card,
                counterEntry.Selection,
                counterEntry.ResponseTargetEntryId);
            bool announcementConcealed = counterCard.concealUseAnnouncement;
            bool waitsForCounter = !counterCard.skipCounterResponse;
            BeginResponseWindow(counterEntry.EntryId, waitsForCounter);
            if (waitsForCounter)
                RegisterServerKnownNoResponses();

            PendingCardEntry root = GetRootEntry();
            bool rootAnnouncementConcealed = root.Card.concealUseAnnouncement &&
                                             !root.IsTrapTrigger;
            CardResponseResolution projected = ResolveResponseStack();
            gameStateBroadcaster.BroadcastCardUseStarted(
                cardPlayId,
                counterEntry.EntryId,
                responder.PlayerId,
                networkCardId,
                announcementConcealed,
                waitsForCounter,
                counterSelection,
                root.EntryId,
                root.PlayerId,
                rootNetworkCardId,
                rootAnnouncementConcealed,
                projected.GetSelection(root.EntryId),
                root.IsTrapTrigger,
                (float)_sessionSettings.CardResponseTimeout.TotalSeconds);
            previousWindow?.TrySetResult(false);
            return true;
        }

        private void BeginPendingCardUse(
            int cardPlayId,
            PendingCardEntry rootEntry,
            int requiredClientCount,
            bool waitsForCounter)
        {
            _pendingCardPlayId = cardPlayId;
            _requiredClientCount = Math.Max(0, requiredClientCount);
            _pendingStack.Clear();
            _pendingStack.Add(rootEntry);
            BeginResponseWindow(rootEntry.EntryId, waitsForCounter);
        }

        private void BeginResponseWindow(int entryId, bool waitsForCounter)
        {
            _pendingEntryId = entryId;
            _responseWindowOpenedAt = Time.realtimeSinceStartupAsDouble;
            _expectedResponseCount = waitsForCounter ? _requiredClientCount : 0;
            _pendingWaitsForCounter = waitsForCounter;
            _pendingCounterAccepted = false;
            _noResponseClientIds.Clear();
            _allResponsesTcs = waitsForCounter
                ? new UniTaskCompletionSource<bool>()
                : null;

            if (waitsForCounter && _expectedResponseCount == 0)
                _allResponsesTcs.TrySetResult(true);
        }

        private async UniTask WaitForCardResponsesAsync()
        {
            while (true)
            {
                int entryId = _pendingEntryId;
                bool waitsForCounter = _pendingWaitsForCounter;
                UniTaskCompletionSource<bool> responseWindow = _allResponsesTcs;
                double openedAt = _responseWindowOpenedAt;

                if (waitsForCounter)
                {
                    double timeoutSeconds = ResponseWindowTiming.GetRemainingSeconds(
                        openedAt,
                        Time.realtimeSinceStartupAsDouble,
                        _sessionSettings.CardResponseTimeout.TotalSeconds);
                    (bool responseCompleted, _) = await UniTask.WhenAny(
                        responseWindow.Task,
                        UniTask.Delay(
                            TimeSpan.FromSeconds(timeoutSeconds),
                            ignoreTimeScale: true));

                    // 완료된 응답 창을 즉시 닫아 타임아웃 직후의 늦은 요청을 거부합니다.
                    if (entryId == _pendingEntryId)
                    {
                        _pendingWaitsForCounter = false;
                        _allResponsesTcs = null;
                        if (!responseCompleted)
                        {
                            Debug.Log(
                                $"[CardFlowService] Response window {entryId} timed out after " +
                                $"{_sessionSettings.CardResponseTimeout.TotalSeconds:0.##} seconds.");
                        }
                    }
                }

                double minimumSeconds = ResponseWindowTiming.GetRemainingSeconds(
                    openedAt,
                    Time.realtimeSinceStartupAsDouble,
                    MinimumResponseTime.TotalSeconds);
                if (minimumSeconds > 0d)
                {
                    await UniTask.Delay(
                        TimeSpan.FromSeconds(minimumSeconds),
                        ignoreTimeScale: true);
                }

                // 대기 중 새 카운터가 쌓였다면 새로 열린 응답 창을 이어서 기다립니다.
                if (entryId == _pendingEntryId)
                    return;
            }
        }

        private void RegisterServerKnownNoResponses()
        {
            PendingCardEntry currentEntry = GetCurrentEntry();
            PendingCardEntry rootEntry = GetRootEntry();
            if (currentEntry == null || rootEntry == null)
                return;

            var allClientIds = new HashSet<int>();
            var clientsWithCounter = new HashSet<int>();
            IReadOnlyList<CardData> counterCards =
                _cardDatabase.GetCardAllCardsByType(CardType.Counter);

            List<int> playerIds = _playerRegistry.GetSortedPlayerIds();
            for (int playerIndex = 0; playerIndex < playerIds.Count; playerIndex++)
            {
                int playerId = playerIds[playerIndex];
                if (!_playerRegistry.TryGet(playerId, out NetworkPlayer player) ||
                    !player.Owner.IsValid)
                {
                    continue;
                }

                int clientId = player.Owner.ClientId;
                allClientIds.Add(clientId);
                if (playerId == currentEntry.PlayerId || counterCards == null)
                    continue;

                for (int cardIndex = 0; cardIndex < counterCards.Count; cardIndex++)
                {
                    CardData counterCard = counterCards[cardIndex];
                    if (player.ServerHasCard(counterCard.namespaceId) &&
                        CardResponseRules.CanRespond(
                            counterCard,
                            CreateResponseContext(playerId),
                            currentEntry.Card.concealUseAnnouncement,
                            rootEntry.Card.concealUseAnnouncement))
                    {
                        clientsWithCounter.Add(clientId);
                        break;
                    }
                }
            }

            // 손패 판정은 서버에서도 수행해 클라이언트 누락이나 변조가 진행을 막지 않게 합니다.
            foreach (int clientId in allClientIds)
            {
                if (!clientsWithCounter.Contains(clientId))
                {
                    ServerRegisterNoResponse(
                        _pendingCardPlayId,
                        _pendingEntryId,
                        clientId);
                }
            }
        }

        private CardResponseContext CreateResponseContext(int responderPlayerId)
        {
            PendingCardEntry current = GetCurrentEntry();
            PendingCardEntry root = GetRootEntry();
            CardResponseResolution projected = ResolveResponseStack();
            return new CardResponseContext(
                responderPlayerId,
                current.EntryId,
                current.PlayerId,
                current.Card,
                projected.GetSelection(current.EntryId),
                root.EntryId,
                root.PlayerId,
                root.Card,
                projected.GetSelection(root.EntryId),
                rootIsTrapTrigger: root.IsTrapTrigger);
        }

        private CardResponseResolution ResolveResponseStack()
        {
            PendingCardEntry root = GetRootEntry();
            return CardResponseStackResolver.Resolve(
                _pendingStack,
                new CardResponseResolution(),
                counter => counter.EntryId,
                counter => counter.Selection,
                (counter, resolution) =>
                {
                    var context = new CardResponseContext(
                        counter.PlayerId,
                        counter.EntryId,
                        counter.PlayerId,
                        counter.Card,
                        resolution.GetSelection(counter.EntryId),
                        root.EntryId,
                        root.PlayerId,
                        root.Card,
                        resolution.GetSelection(root.EntryId),
                        counter.ResponseTargetEntryId,
                        counter.Selection,
                        root.IsTrapTrigger);
                    CardResponseRules.Apply(counter.Card, context, resolution);
                });
        }

        private PendingCardEntry GetRootEntry()
        {
            return _pendingStack.Count > 0 ? _pendingStack[0] : null;
        }

        private PendingCardEntry GetCurrentEntry()
        {
            return _pendingStack.Count > 0 ? _pendingStack[^1] : null;
        }

        private int NextEntryId()
        {
            int entryId = _nextEntryId++;
            if (_nextEntryId <= 0)
                _nextEntryId = 1;
            return entryId;
        }

        private int NextCardPlayId()
        {
            int cardPlayId = _nextCardPlayId++;
            if (_nextCardPlayId <= 0)
                _nextCardPlayId = 1;
            return cardPlayId;
        }

        private void EndPendingCardUse()
        {
            _pendingCardPlayId = 0;
            _pendingEntryId = 0;
            _requiredClientCount = 0;
            _expectedResponseCount = 0;
            _responseWindowOpenedAt = 0d;
            _pendingWaitsForCounter = false;
            _pendingCounterAccepted = false;
            _pendingStack.Clear();
            _noResponseClientIds.Clear();
            _allResponsesTcs = null;
        }

        private bool IsSelectionValid(int ownerPlayerId, in CardUseSelection selection, CardData card)
        {
            if (!selection.IsValid || card == null)
                return false;

            CardTargetSelector.CardTargetSelectionMode mode =
                card.targetSelector?.SelectionMode ?? CardTargetSelector.CardTargetSelectionMode.Self;

            if (mode == CardTargetSelector.CardTargetSelectionMode.Self)
                return selection.PlayerId == ownerPlayerId && selection.TileIndex < 0;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectNumber)
            {
                return selection.PlayerId == ownerPlayerId &&
                       selection.TileIndex is >= 1 and <= 6;
            }

            if (!_playerRegistry.TryGet(selection.PlayerId, out _))
                return false;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectPlayer)
                return selection.TileIndex < 0;

            return selection.TileIndex >= 0 && selection.TileIndex < _boardService.TrackLength;
        }

    }
}
