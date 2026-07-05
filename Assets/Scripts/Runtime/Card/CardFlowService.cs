using Cysharp.Threading.Tasks;
using Runtime.GameFlow;
using Runtime.Network;

namespace Runtime.Card
{
    public class CardFlowService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly ICardDatabase _cardDatabase;
        private readonly ICardEffectResolver _cardEffectResolver;

        public CardFlowService(
            IGameFlowService gameFlowService,
            ICardDatabase cardDatabase,
            ICardEffectResolver cardEffectResolver)
        {
            _gameFlowService = gameFlowService;
            _cardDatabase = cardDatabase;
            _cardEffectResolver = cardEffectResolver;
        }

        public UniTask<bool> ServerTryUseCardAsync(NetworkPlayer player, int handCardInstanceId)
        {
            int targetPlayerId = player != null ? player.PlayerId : -1;
            return ServerTryUseCardAsync(player, handCardInstanceId, targetPlayerId);
        }

        public async UniTask<bool> ServerTryUseCardAsync(NetworkPlayer player, int handCardInstanceId, int targetPlayerId)
        {
            if (player == null)
                return false;

            if (_gameFlowService.CurrentTurnPlayerId.CurrentValue != player.PlayerId)
                return false;

            if (!player.ServerTryGetHandCard(handCardInstanceId, out HandCard handCard))
                return false;

            if (!_cardDatabase.TryGetCardData(handCard.CardId, out CardData card))
                return false;

            if (!player.ServerTryRemoveCardByInstanceId(handCardInstanceId, out int removedCardId))
                return false;

            if (removedCardId != handCard.CardId)
                return false;

            await _cardEffectResolver.PlayCardAsync(player.PlayerId, targetPlayerId, card);
            return true;
        }
    }
}
