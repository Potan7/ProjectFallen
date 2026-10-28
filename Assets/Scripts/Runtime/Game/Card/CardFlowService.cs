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
    /// <summary>
    /// 카드 사용의 전체 생명주기(클라이언트 타깃팅 준비, 서버 유효성 검증, 카운터 체인/대응 창 관리,
    /// 역순 스택 해결 및 카드 효과/체크포인트 실행)를 관장하는 핵심 서비스입니다.
    /// </summary>
    public class CardFlowService
    {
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
        private readonly CardResponseCoordinator _responseCoordinator;
        private readonly Phase5CardStateService _phase5State;

        private int _nextCardPlayId = 1;
        private int _actionCardsUsedThisTurn;
        private int _actionCardLimitThisTurn = 1;
        private bool _actionCardLimitDisabledThisTurn;
        private bool _isResolvingCardUse;

        public bool IsCardUsePending => _isResolvingCardUse || _responseCoordinator.HasPendingCardPlay;
        public int ActionCardsUsedThisTurn => _actionCardsUsedThisTurn;
        public int ActionCardLimitThisTurn => _actionCardLimitThisTurn;
        public bool IsActionCardLimitReached => _actionCardsUsedThisTurn >= _actionCardLimitThisTurn && !IsActionLimitDisabled();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public int DebugPendingCardPlayId => _responseCoordinator.PendingCardPlayId;
        public int DebugPendingEntryId => _responseCoordinator.PendingEntryId;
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
            GameLogService gameLogService,
            CardResponseCoordinator responseCoordinator,
            Phase5CardStateService phase5State)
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
            _responseCoordinator = responseCoordinator;
            _phase5State = phase5State;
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

                if (selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectDirection)
                {
                    int choice = await _uiTargetSelector.SelectChoiceAsync(Phase4ChoicePrompt.PotatoDirection, cancellationToken);
                    return new CardUseSelection(localPlayerId, choice == 0 ? -1 : 1);
                }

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

        /// <summary>
        /// 서버 권한으로 카드 사용 요청을 검증하고, 카운터 대응 창을 연 뒤 스택을 역순으로 해결하여 카드 효과를 적용합니다.
        /// </summary>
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
            var rootEntry = new CardResponseCoordinator.PendingCardEntry
            {
                EntryId = _responseCoordinator.NextEntryId(),
                PlayerId = player.PlayerId,
                Card = card,
                Selection = selection,
                ResponseTargetEntryId = -1,
            };
            _responseCoordinator.BeginPendingCardUse(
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
                _responseCoordinator.RegisterServerKnownNoResponses();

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

                await _responseCoordinator.WaitForCardResponsesAsync();

                // 모든 대응이 끝난 뒤 기존 카드 효과 실행 흐름을 그대로 시작합니다.
                gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);
                announcementClosed = true;

                CardResponseResolution responseResolution = _responseCoordinator.ResolveResponseStack();
                bool rootCancelled = responseResolution.IsCancelled(rootEntry.EntryId);
                CardUseSelection resolvedSelection =
                    responseResolution.GetSelection(rootEntry.EntryId);
                _responseCoordinator.EndPendingCardUse();

                // 대상 변경도 서버에서 원본 카드의 대상 규칙을 다시 검증합니다.
                if (!rootCancelled &&
                    !_responseCoordinator.IsSelectionValid(player.PlayerId, resolvedSelection, card))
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
                    if (_actionCardsUsedThisTurn < int.MaxValue) _actionCardsUsedThisTurn++;
                    gameStateBroadcaster.BroadcastActionCardLimitReached(IsActionCardLimitReached);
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

                if (card.actionCardLimitBehavior == ActionCardLimitBehavior.DisableForTurn ||
                    _phase5State.IsLawless(player.PlayerId))
                {
                    _actionCardLimitDisabledThisTurn = true;
                }
                if (card.actionCardLimitChange != 0 || _actionCardLimitDisabledThisTurn)
                    ServerChangeActionCardLimit(card.actionCardLimitChange, gameStateBroadcaster);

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
                    movement => _boardSlotResolver.ResolveAsync(movement, result.Output, gameStateBroadcaster, requiredClientCount));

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
                if (!announcementClosed && !_sessionSettings.CancellationToken.IsCancellationRequested)
                    gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);

                _responseCoordinator.EndPendingCardUse();
                _gameLogService.Discard(cardPlayId);
                _isResolvingCardUse = false;
            }
        }

        public void ServerResetActionCardLimit()
        {
            _actionCardsUsedThisTurn = 0;
            _actionCardLimitThisTurn = 1;
            _actionCardLimitDisabledThisTurn = false;
        }

        public void ServerChangeActionCardLimit(int change, INetworkGameStateBroadcaster broadcaster)
        {
            // 사용 횟수는 보존하고 현재 턴의 총 한도만 바꿉니다. 무제한 효과는 별도로 유지합니다.
            _actionCardLimitThisTurn = (int)Math.Clamp((long)_actionCardLimitThisTurn + change, 0L, int.MaxValue);
            broadcaster?.BroadcastActionCardLimitReached(IsActionCardLimitReached);
        }

        private bool ServerCanUseActionCard(CardData card)
        {
            if (card.cardType != CardType.Normal ||
                card.actionCardLimitBehavior != ActionCardLimitBehavior.Consume)
            {
                return true;
            }

            return !IsActionCardLimitReached;
        }

        private bool IsActionLimitDisabled() => _actionCardLimitDisabledThisTurn ||
            _phase5State.IsLawless(_gameFlowService.CurrentTurnPlayerId.CurrentValue);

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

                for (int conditionIndex = 0; conditionIndex < (card.useConditions?.Count ?? 0); conditionIndex++)
                    if (card.useConditions[conditionIndex] is AtStartTileCondition &&
                        (!_uiState.PlayerPositions.TryGetValue(playerId, out int position) || position != 0))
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

            if (_responseCoordinator.HasPendingCardPlay ||
                !_cardDatabase.TryGetNetworkCardId(
                    trap.SourceCard.namespaceId,
                    out ulong networkCardId))
            {
                Debug.LogError("[CardFlowService] Trap response window could not be opened.");
                return true;
            }

            int cardPlayId = NextCardPlayId();
            var selection = new CardUseSelection(subjectPlayerId);
            var rootEntry = new CardResponseCoordinator.PendingCardEntry
            {
                EntryId = _responseCoordinator.NextEntryId(),
                PlayerId = trap.OwnerPlayerId,
                Card = trap.SourceCard,
                Selection = selection,
                ResponseTargetEntryId = -1,
                IsTrapTrigger = true,
            };

            // 설치 중에는 비공개여도, 발동 순간에는 모든 플레이어에게 정체를 공개합니다.
            bool announcementConcealed = false;
            bool waitsForCounter = !trap.SourceCard.skipCounterResponse;
            _responseCoordinator.BeginPendingCardUse(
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
                _responseCoordinator.RegisterServerKnownNoResponses();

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

                await _responseCoordinator.WaitForCardResponsesAsync();
                CardResponseResolution resolution = _responseCoordinator.ResolveResponseStack();
                _gameLogService.BroadcastResolved(
                    cardPlayId,
                    resolution,
                    gameStateBroadcaster);
                bool cancelled = resolution.IsCancelled(rootEntry.EntryId);
                if (cancelled && _responseCoordinator.TryFindRootCanceller(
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
                if (!_sessionSettings.CancellationToken.IsCancellationRequested)
                    gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);
                _responseCoordinator.EndPendingCardUse();
                _gameLogService.Discard(cardPlayId);
            }
        }

        public bool ClientCanUseCounter(
            int handCardInstanceId,
            int responderPlayerId,
            in CardUseAnnouncement announcement)
        {
            return _responseCoordinator.ClientCanUseCounter(
                handCardInstanceId,
                responderPlayerId,
                announcement);
        }

        public void ServerRegisterNoResponse(
            int cardPlayId,
            int entryId,
            int clientId)
        {
            _responseCoordinator.ServerRegisterNoResponse(cardPlayId, entryId, clientId);
        }

        public bool ServerTryUseCounterCard(
            NetworkPlayer responder,
            int handCardInstanceId,
            int cardPlayId,
            int entryId,
            CardUseSelection counterSelection,
            INetworkGameStateBroadcaster gameStateBroadcaster)
        {
            return _responseCoordinator.ServerTryUseCounterCard(
                responder,
                handCardInstanceId,
                cardPlayId,
                entryId,
                counterSelection,
                gameStateBroadcaster);
        }

        private bool IsSelectionValid(int ownerPlayerId, in CardUseSelection selection, CardData card)
        {
            return _responseCoordinator.IsSelectionValid(ownerPlayerId, selection, card);
        }

        private int NextCardPlayId()
        {
            int cardPlayId = _nextCardPlayId++;
            if (_nextCardPlayId <= 0)
                _nextCardPlayId = 1;
            return cardPlayId;
        }
    }
}
