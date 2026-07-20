using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class DiceRollRangeCondition : TrapTriggerCondition
    {
        [Range(1, 6)]
        [SerializeField] private int minimum = 4;

        [Range(1, 6)]
        [SerializeField] private int maximum = 6;

        public override bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload)
        {
            if (payload is not DiceRolledTriggerPayload diceRolled ||
                trap.Binding.Kind != TrapBindingKind.Player ||
                trap.Binding.PlayerId != diceRolled.SubjectPlayerId)
            {
                return false;
            }

            int min = Mathf.Min(minimum, maximum);
            int max = Mathf.Max(minimum, maximum);
            return diceRolled.OriginalValue >= min && diceRolled.OriginalValue <= max;
        }
    }
}
