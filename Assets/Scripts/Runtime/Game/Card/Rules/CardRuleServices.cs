using Runtime.Game.Board;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;

namespace Runtime.Game.Card
{
    public sealed class CardRuleServices
    {
        public IPlayerMovementService Movement { get; }
        public ICardService Cards { get; }
        public DraftService Drafts { get; }
        public NetworkPlayerRegistry Players { get; }
        public IBoardService Board { get; }
        public IGameFlowService GameFlow { get; }
        public ITrapRegistry Traps { get; }
        public PlayerStatisticsService Statistics { get; }
        public Phase2CardStateService Phase2State { get; }
        public Phase3CardStateService Phase3State { get; }
        public Phase4CardStateService Phase4State { get; }
        public Phase5CardStateService Phase5State { get; }
        public MovementRangeEffectService RangeEffects { get; }

        public CardRuleServices(
            IPlayerMovementService movement,
            ICardService cards,
            DraftService drafts,
            NetworkPlayerRegistry players,
            IBoardService board,
            IGameFlowService gameFlow,
            ITrapRegistry traps,
            PlayerStatisticsService statistics,
            Phase2CardStateService phase2State,
            Phase3CardStateService phase3State,
            Phase4CardStateService phase4State,
            MovementRangeEffectService rangeEffects,
            Phase5CardStateService phase5State)
        {
            Movement = movement;
            Cards = cards;
            Drafts = drafts;
            Players = players;
            Board = board;
            GameFlow = gameFlow;
            Traps = traps;
            Statistics = statistics;
            Phase2State = phase2State;
            Phase3State = phase3State;
            Phase4State = phase4State;
            RangeEffects = rangeEffects;
            Phase5State = phase5State;
        }
    }
}
