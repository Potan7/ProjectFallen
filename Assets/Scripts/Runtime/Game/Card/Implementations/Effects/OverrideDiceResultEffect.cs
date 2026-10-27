using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class OverrideDiceResultEffect : CardEffect
    {
        public OverrideDiceResultEffect() { }
        public OverrideDiceResultEffect(int result) { value = result; }
        [Range(1, 6)]
        [SerializeField] private int value = 1;

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.TriggerPayload is DiceRolledTriggerPayload diceRolled)
                diceRolled.OverrideValue(value);
            else
                Debug.LogWarning("[OverrideDiceResultEffect] This effect requires a dice-roll trigger.");

            return UniTask.CompletedTask;
        }
    }
}
