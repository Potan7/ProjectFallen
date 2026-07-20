using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;

namespace Runtime.Game.GameFlow
{
    public class TurnStartService
    {
        private readonly CardType[] _turnDrawCardTypes =
        {
            CardType.Normal,
            CardType.Trap,
            CardType.Counter,
        };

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

            int cardId = _cardService.DrawCard(_turnDrawCardTypes);
            if (cardId >= 0)
                player.ServerAddCard(cardId);

            return UniTask.CompletedTask;
        }
    }
}
