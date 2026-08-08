using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class MoveCardEffect : CardEffect
    {
        [SerializeField] private int moveCount = 1;
        [SerializeField] private MovementType movementType = MovementType.WalkAndJump;
        [SerializeField] private bool triggerLandingSlot;

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Movement.TryMoveBy(
                    targetPlayerId,
                    moveCount,
                    movementType,
                    out PlayerMovementData movement))
            {
                movement.TriggerBoardSlot = triggerLandingSlot;
                context.Output.AddMovement(movement);
            }

            return UniTask.CompletedTask;
        }
    }
}
