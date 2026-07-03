using Cysharp.Threading.Tasks;
using Runtime.Card;
using Runtime.Network;

namespace Runtime.GameFlow
{
    public class TurnStartService
    {
        private readonly ICardService _cardService;
        private readonly NetworkPlayerRegistry _players;

        public TurnStartService(
            ICardService cardService,
            NetworkPlayerRegistry players)
        {
            _cardService = cardService;
            _players = players;
        }

        public UniTask HandleTurnStartedAsync(int playerId)
        {
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return UniTask.CompletedTask;

            int cardId = _cardService.DrawCard(CardType.Normal);
            player.ServerAddCard(cardId);

            return UniTask.CompletedTask;
        }
    }
}