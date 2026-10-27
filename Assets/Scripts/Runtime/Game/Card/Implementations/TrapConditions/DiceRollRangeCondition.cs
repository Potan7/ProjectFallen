using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class DiceRollRangeCondition : TrapTriggerCondition
    {
        public DiceRollRangeCondition() { }
        public DiceRollRangeCondition(int min, int max) { minimum = min; maximum = max; }
        [Range(1, 6)]
        [SerializeField] private int minimum = 4;

        [Range(1, 6)]
        [SerializeField] private int maximum = 6;

        public override bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload)
        {
            if (payload is not DiceRolledTriggerPayload diceRolled)
                return false;

            bool targetMatches = trap.Binding.Kind switch
            {
                TrapBindingKind.TargetPlayer =>
                    trap.Binding.PlayerId == diceRolled.SubjectPlayerId,
                TrapBindingKind.Global =>
                    trap.Binding.IncludesOwner ||
                    trap.OwnerPlayerId != diceRolled.SubjectPlayerId,
                _ => false,
            };
            if (!targetMatches)
                return false;

            int min = Mathf.Min(minimum, maximum);
            int max = Mathf.Max(minimum, maximum);
            return diceRolled.OriginalValue >= min && diceRolled.OriginalValue <= max;
        }
    }
}
