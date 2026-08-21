namespace Runtime.Game.Card
{
    public abstract class TrapTriggerPayload
    {
        public int SubjectPlayerId { get; }

        protected TrapTriggerPayload(int subjectPlayerId)
        {
            SubjectPlayerId = subjectPlayerId;
        }
    }

    public sealed class PlayerLandedTriggerPayload : TrapTriggerPayload
    {
        public int TileIndex { get; }
        public ArmedTrapInstance LandedTileTrap { get; internal set; }

        public PlayerLandedTriggerPayload(int playerId, int tileIndex)
            : base(playerId)
        {
            TileIndex = tileIndex;
        }
    }

    public sealed class CardDiscardedTriggerPayload : TrapTriggerPayload
    {
        public int DiscardCount { get; }

        public CardDiscardedTriggerPayload(int playerId, int discardCount)
            : base(playerId)
        {
            DiscardCount = discardCount;
        }
    }

    public sealed class DiceRolledTriggerPayload : TrapTriggerPayload
    {
        public int OriginalValue { get; }
        public int CurrentValue { get; private set; }

        public DiceRolledTriggerPayload(int playerId, int rolledValue)
            : base(playerId)
        {
            OriginalValue = rolledValue;
            CurrentValue = rolledValue;
        }

        public void OverrideValue(int value)
        {
            CurrentValue = value;
        }
    }
}
