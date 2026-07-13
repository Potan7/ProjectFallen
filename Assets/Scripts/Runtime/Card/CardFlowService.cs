using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.GameFlow;
using Runtime.Network;
using Runtime.Presentation;
using Runtime.UI.GamePlay;
using UnityEngine;
using ZLinq;
using UICardTargetSelector = Runtime.UI.GamePlay.CardTargetSelector;

namespace Runtime.Card
{
    public class CardFlowService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly ICardDatabase _cardDatabase;
        private readonly ICardEffectResolver _cardEffectResolver;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly GameUIState _uiState;
        private readonly UICardTargetSelector _uiTargetSelector;

        public CardFlowService(
            IGameFlowService gameFlowService,
            ICardDatabase cardDatabase,
            ICardEffectResolver cardEffectResolver,
            IMovementPresentationDispatcher movementDispatcher,
            GameUIState uiState,
            UICardTargetSelector uiTargetSelector)
        {
            _gameFlowService = gameFlowService;
            _cardDatabase = cardDatabase;
            _cardEffectResolver = cardEffectResolver;
            _movementDispatcher = movementDispatcher;
            _uiState = uiState;
            _uiTargetSelector = uiTargetSelector;
        }

        public async UniTask<int> ClientPrepareTargetAsync(int handCardInstanceId, int localPlayerId, CancellationToken cancellationToken = default)
        {
            if (_uiState.CurrentTurnPlayerId.CurrentValue != localPlayerId)
            {
                Debug.LogWarning($"[CardFlowService] Player {localPlayerId} tried to prepare target for card {handCardInstanceId} but current turn player is {_uiState.CurrentTurnPlayerId.CurrentValue}.");
                return -1;
            }

            var hand = _uiState.LocalPlayerHand.Value;
            if (hand == null)
            {
                Debug.LogWarning($"[CardFlowService] Local player {localPlayerId}'s hand is null.");
                return -1;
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
                return -1;
            }

            if (!_cardDatabase.TryGetCardData(handCard.CardId, out CardData cardData))
            {
                Debug.LogError($"[CardFlowService] CardData for Card ID {handCard.CardId} not found.");
                return -1;
            }

            int targetPlayerId = localPlayerId;
            if (cardData.targetSelector.SelectionMode != CardTargetSelector.CardTargetSelectionMode.Self)
            {
                try
                {
                    targetPlayerId = await _uiTargetSelector.SelectAsync(cancellationToken);
                }
                catch (System.OperationCanceledException)
                {
                    Debug.Log("[CardFlowService] Card target selection was canceled.");
                    return -1;
                }
            }

            return targetPlayerId;
        }

        public async UniTask<bool> ServerTryUseCardAsync(
            NetworkPlayer player,
            int handCardInstanceId,
            int targetPlayerId,
            int requiredClientCount,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (player == null)
                return false;

            if (_gameFlowService.CurrentTurnPlayerId.CurrentValue != player.PlayerId)
                return false;

            if (!player.ServerTryGetHandCard(handCardInstanceId, out HandCard handCard))
                return false;

            if (!_cardDatabase.TryGetCardData(handCard.CardId, out CardData card))
                return false;

            if (!_cardEffectResolver.CanPlayCard(player.PlayerId, targetPlayerId, card))
                return false;

            if (!player.ServerTryRemoveCardByInstanceId(handCardInstanceId, out int removedCardId))
                return false;

            if (removedCardId != handCard.CardId)
                return false;

            CardResolutionResult result = await _cardEffectResolver.PlayCardAsync(
                player.PlayerId,
                targetPlayerId,
                card);

            if (!result.Succeeded)
                return false;

            for (int i = 0; i < result.Output.Movements.Count; i++)
            {
                await _movementDispatcher.DispatchAsync(
                    result.Output.Movements[i],
                    requiredClientCount,
                    movementBroadcaster);
            }

            return true;
        }
    }
}
