using Cysharp.Threading.Tasks;
using Runtime.Serialization;
using UnityEngine;

namespace Runtime.Card
{
    [System.Serializable]
    public sealed class MoveCardEffect : CardEffect
    {
        [SerializeField] private int moveCount = 1;
        [SerializeField] private MovementType movementType = MovementType.WalkAndJump;

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Movement.TryMoveBy(
                    targetPlayerId,
                    moveCount,
                    movementType,
                    out PlayerMovementData movement))
            {
                context.Output.AddMovement(movement);
            }

            return UniTask.CompletedTask;
        }
    }
}
