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
            if (player == null)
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

            if (!player.ServerTryRemoveCardByInstanceId(
                    handCardInstanceId,
                    out string removedNamespaceId))
                return false;

            if (!string.Equals(
                    removedNamespaceId,
                    handCard.NamespaceId,
                    System.StringComparison.Ordinal))
            {
                return false;
            }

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
