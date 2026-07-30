using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class ArmTrapEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            TrapDefinition definition = context.SourceCard?.trapDefinition;
            if (definition?.binding == null)
            {
                Debug.LogWarning("[ArmTrapEffect] Trap definition or binding is missing.");
                return UniTask.CompletedTask;
            }

            if (!definition.binding.TryCreateBinding(context, targetPlayerId, out TrapBinding binding))
            {
                Debug.LogWarning("[ArmTrapEffect] Failed to create a valid trap binding.");
                return UniTask.CompletedTask;
            }

            if (!context.Services.Traps.TryArm(
                    context.OwnerPlayerId,
                    targetPlayerId,
                    context.SourceCard,
                    binding,
                    out _))
            {
                Debug.LogWarning($"[ArmTrapEffect] Failed to arm card {context.SourceCard.namespaceId}.");
            }

            return UniTask.CompletedTask;
        }
    }
}
