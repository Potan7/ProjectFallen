using Runtime.Board;
using Runtime.GameFlow;
using Runtime.Network;

namespace Runtime.Card
{
    public sealed class CardRuleServices
    {
        public IPlayerMovementService Movement { get; }
        public ICardService Cards { get; }
        public NetworkPlayerRegistry Players { get; }
        public IBoardService Board { get; }
        public IGameFlowService GameFlow { get; }

        public CardRuleServices(
            IPlayerMovementService movement,
            ICardService cards,
            NetworkPlayerRegistry players,
            IBoardService board,
            IGameFlowService gameFlow)
        {
            Movement = movement;
            Cards = cards;
            Players = players;
            Board = board;
            GameFlow = gameFlow;
        }
    }
}
