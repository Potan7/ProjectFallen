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
                    out ArmedTrapInstance trap))
            {
                Debug.LogWarning($"[ArmTrapEffect] Failed to arm card {context.SourceCard.namespaceId}.");
                return UniTask.CompletedTask;
            }

            // 네트워크 알림은 규칙 실행이 끝난 뒤 서버 진입점에서 처리한다.
            context.Output.AddArmedTrap(trap);
            return UniTask.CompletedTask;
        }
    }
}
