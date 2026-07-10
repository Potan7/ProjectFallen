using Cysharp.Threading.Tasks;
using Runtime.GameFlow;
using Runtime.Network;
using Runtime.Presentation;

namespace Runtime.Card
{
    public class CardFlowService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly ICardDatabase _cardDatabase;
        private readonly ICardEffectResolver _cardEffectResolver;
        private readonly IMovementPresentationDispatcher _movementDispatcher;

        public CardFlowService(
            IGameFlowService gameFlowService,
            ICardDatabase cardDatabase,
            ICardEffectResolver cardEffectResolver,
            IMovementPresentationDispatcher movementDispatcher)
        {
            _gameFlowService = gameFlowService;
            _cardDatabase = cardDatabase;
            _cardEffectResolver = cardEffectResolver;
            _movementDispatcher = movementDispatcher;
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
