using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Board;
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
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly VictoryService _victoryService;
        private readonly GameUIState _uiState;
        private readonly ClientPlayerHandStore _playerHandStore;
        private readonly UICardTargetSelector _uiTargetSelector;

        private readonly HashSet<int> _noResponseClientIds = new();
        private UniTaskCompletionSource<bool> _allResponsesTcs;
        private int _nextCardPlayId = 1;
        private int _pendingCardPlayId;
        private int _expectedResponseCount;
        private bool _pendingWaitsForCounter;
        private int _pendingSourcePlayerId = -1;
        private CardData _pendingSourceCard;
        private CardUseSelection _pendingSourceSelection;
        private CardResponseResolution _pendingResponseResolution;
        private bool _pendingCounterAccepted;

        public bool IsCardUsePending => _pendingCardPlayId > 0;

        public CardFlowService(
            IGameFlowService gameFlowService,
            ICardDatabase cardDatabase,
            ICardEffectResolver cardEffectResolver,
            IBoardService boardService,
            TrapTriggerResolver trapTriggerResolver,
            NetworkPlayerRegistry playerRegistry,
            IMovementPresentationDispatcher movementDispatcher,
            VictoryService victoryService,
            GameUIState uiState,
            ClientPlayerHandStore playerHandStore,
            UICardTargetSelector uiTargetSelector)
        {
            _gameFlowService = gameFlowService;
            _cardDatabase = cardDatabase;
            _cardEffectResolver = cardEffectResolver;
            _boardService = boardService;
            _trapTriggerResolver = trapTriggerResolver;
            _playerRegistry = playerRegistry;
            _movementDispatcher = movementDispatcher;
            _victoryService = victoryService;
            _uiState = uiState;
            _playerHandStore = playerHandStore;
            _uiTargetSelector = uiTargetSelector;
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

                if (selectionMode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile)
                {
                    // 타일 자체가 대상 플레이어 라인과 인덱스를 모두 가지고 있습니다.
                    BoardTileSelection tileSelection =
                        await _uiTargetSelector.SelectTileAsync(cancellationToken);
                    return new CardUseSelection(
                        tileSelection.PlayerId,
                        tileSelection.TileIndex);
                }

                int targetPlayerId = await _uiTargetSelector.SelectAsync(cancellationToken);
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

            int cardPlayId = _nextCardPlayId++;
            if (_nextCardPlayId <= 0)
                _nextCardPlayId = 1;

            bool waitsForCounter = !card.skipCounterResponse;
            BeginPendingCardUse(
                cardPlayId,
                waitsForCounter ? requiredClientCount : 0,
                waitsForCounter,
                player.PlayerId,
                card,
                selection);
            if (waitsForCounter)
                RegisterServerKnownNoResponses(player.PlayerId);

            bool announcementClosed = false;
            try
            {
                gameStateBroadcaster.BroadcastCardUseStarted(
                    cardPlayId,
                    player.PlayerId,
                    networkCardId,
                    waitsForCounter,
                    selection);

                await WaitForCardResponsesAsync();

                // 모든 대응이 끝난 뒤 기존 카드 효과 실행 흐름을 그대로 시작합니다.
                gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);
                announcementClosed = true;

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

                if (_pendingResponseResolution.IsCancelled)
                    return true;

                CardResolutionResult result = await _cardEffectResolver.PlayCardAsync(
                    player.PlayerId,
                    selection,
                    card);

                if (!result.Succeeded)
                    return false;

                await _trapTriggerResolver.ResolveMovementCheckpointsAsync(result.Output);

                // 카드와 연쇄 함정까지 반영된 최종 서버 위치로 승리를 판정합니다.
                bool gameEnded = _victoryService.TryResolve(
                    result.Output,
                    out int winnerPlayerId);

                for (int i = 0; i < result.Output.ArmedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapPlacement(result.Output.ArmedTraps[i]);

                for (int i = 0; i < result.Output.Movements.Count; i++)
                {
                    await _movementDispatcher.DispatchAsync(
                        result.Output.Movements[i],
                        requiredClientCount,
                        movementBroadcaster);
                }

                // 말이 함정 칸에 도착한 연출이 끝난 뒤 인디케이터를 제거합니다.
                for (int i = 0; i < result.Output.ConsumedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapRemoval(result.Output.ConsumedTraps[i]);

                if (gameEnded)
                    gameStateBroadcaster.BroadcastVictory(winnerPlayerId);

                return true;
            }
            finally
            {
                if (!announcementClosed)
                    gameStateBroadcaster.BroadcastCardUseResolved(cardPlayId);

                EndPendingCardUse();
            }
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
                    !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData counterCard) ||
                    !_cardDatabase.TryGetCardData(announcement.NamespaceId, out CardData sourceCard))
                {
                    continue;
                }

                return CardResponseRules.CanRespond(
                    counterCard,
                    new CardResponseContext(
                        responderPlayerId,
                        announcement.PlayerId,
                        sourceCard,
                        announcement.Selection));
            }

            return false;
        }

        public void ServerRegisterNoResponse(int cardPlayId, int clientId)
        {
            if (!_pendingWaitsForCounter ||
                cardPlayId != _pendingCardPlayId ||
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
            INetworkGameStateBroadcaster gameStateBroadcaster)
        {
            if (responder == null ||
                !_pendingWaitsForCounter ||
                _pendingCounterAccepted ||
                cardPlayId != _pendingCardPlayId ||
                responder.PlayerId == _pendingSourcePlayerId ||
                !responder.Owner.IsValid ||
                _noResponseClientIds.Contains(responder.Owner.ClientId) ||
                !responder.ServerTryGetHandCard(handCardInstanceId, out HandCard handCard) ||
                !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData counterCard))
            {
                return false;
            }

            var context = new CardResponseContext(
                responder.PlayerId,
                _pendingSourcePlayerId,
                _pendingSourceCard,
                _pendingSourceSelection);
            if (!CardResponseRules.CanRespond(counterCard, context) ||
                !_cardDatabase.TryGetNetworkCardId(
                    handCard.NamespaceId,
                    out ulong networkCardId))
            {
                return false;
            }

            // 동시에 여러 요청이 와도 첫 유효 대응만 원본 카드에 적용합니다.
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

            CardResponseRules.Apply(counterCard, context, _pendingResponseResolution);
            gameStateBroadcaster.BroadcastCounterCardUsed(
                cardPlayId,
                responder.PlayerId,
                networkCardId);
            _allResponsesTcs?.TrySetResult(true);
            return true;
        }

        private void BeginPendingCardUse(
            int cardPlayId,
            int expectedResponseCount,
            bool waitsForCounter,
            int sourcePlayerId,
            CardData sourceCard,
            CardUseSelection sourceSelection)
        {
            _pendingCardPlayId = cardPlayId;
            _expectedResponseCount = Math.Max(0, expectedResponseCount);
            _pendingWaitsForCounter = waitsForCounter;
            _pendingSourcePlayerId = sourcePlayerId;
            _pendingSourceCard = sourceCard;
            _pendingSourceSelection = sourceSelection;
            _pendingResponseResolution = new CardResponseResolution();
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
            // 대응이 즉시 끝나도 모든 클라이언트가 카드를 볼 최소 시간을 보장합니다.
            UniTask minimumDelay = UniTask.Delay(MinimumResponseTime);
            if (_pendingWaitsForCounter)
                await _allResponsesTcs.Task;

            await minimumDelay;
        }

        private void RegisterServerKnownNoResponses(int sourcePlayerId)
        {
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
                if (playerId == sourcePlayerId || counterCards == null)
                    continue;

                for (int cardIndex = 0; cardIndex < counterCards.Count; cardIndex++)
                {
                    CardData counterCard = counterCards[cardIndex];
                    if (player.ServerHasCard(counterCard.namespaceId) &&
                        CardResponseRules.CanRespond(
                            counterCard,
                            new CardResponseContext(
                                playerId,
                                _pendingSourcePlayerId,
                                _pendingSourceCard,
                                _pendingSourceSelection)))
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
                    ServerRegisterNoResponse(_pendingCardPlayId, clientId);
            }
        }

        private void EndPendingCardUse()
        {
            _pendingCardPlayId = 0;
            _expectedResponseCount = 0;
            _pendingWaitsForCounter = false;
            _pendingSourcePlayerId = -1;
            _pendingSourceCard = null;
            _pendingSourceSelection = default;
            _pendingResponseResolution = null;
            _pendingCounterAccepted = false;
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

            if (!_playerRegistry.TryGet(selection.PlayerId, out _))
                return false;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectPlayer)
                return selection.TileIndex < 0;

            return selection.TileIndex >= 0 && selection.TileIndex < _boardService.TrackLength;
        }

    }
}
