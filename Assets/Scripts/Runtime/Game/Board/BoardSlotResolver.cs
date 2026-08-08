using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Board
{
    public sealed class BoardSlotResolver
    {
        private readonly IBoardService _board;
        private readonly IPlayerMovementService _movement;
        private readonly ICardService _cards;
        private readonly NetworkPlayerRegistry _players;

        public BoardSlotResolver(
            IBoardService board,
            IPlayerMovementService movement,
            ICardService cards,
            NetworkPlayerRegistry players)
        {
            _board = board;
            _movement = movement;
            _cards = cards;
            _players = players;
        }

        public void Resolve(
            in PlayerMovementData movement,
            GameplayResolutionOutput output)
        {
            if (!movement.TriggerBoardSlot)
                return;

            BoardSlotDefinition slot = _board.GetSlot(movement.ToIndex);
            if (slot == null)
                return;

            var context = new BoardSlotContext(
                movement.PlayerId,
                _movement,
                _cards,
                _players,
                output);
            slot.Resolve(context);
        }
    }
}
