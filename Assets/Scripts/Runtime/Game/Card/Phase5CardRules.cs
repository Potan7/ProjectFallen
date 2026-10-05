using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class AtStartTileCondition : CardCondition
    {
        public override bool IsSatisfied(in CardRuleContext context) =>
            context.Services.Players.TryGet(context.OwnerPlayerId, out var player) && player.CurrentPosition.Value == 0;
    }

    [System.Serializable]
    public sealed class PotatoDirectionTargetSelector : CardTargetSelector
    {
        public override CardTargetSelectionMode SelectionMode => CardTargetSelectionMode.SelectDirection;
        public override int SelectTargetPlayerId(in CardRuleContext context) => context.OwnerPlayerId;
    }

    [System.Serializable]
    public sealed class MovePotatoEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Movement.TryMoveBy(targetPlayerId, context.SelectedTileIndex, MovementType.WalkAndJump, out var movement))
                context.Output.AddMovement(movement);
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class GreatDepressionEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            // 패 교체를 마친 뒤 평등 등 버림 반응은 기존 체크포인트에서 해결합니다.
            foreach (int playerId in context.Services.Players.GetSortedPlayerIds())
            {
                if (!context.Services.Players.TryGet(playerId, out var player)) continue;
                int count = player.ServerDiscardRandomCards(player.HandCount.Value);
                context.Output.AddDiscardEvent(playerId, count);
                for (int i = 0; i < count; i++) player.ServerAddCard("core:sick_potato");
            }
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ArmLawlessEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            context.Services.Phase5State.ArmLawless(context.OwnerPlayerId);
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ArmRedButtonEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            context.Services.Phase5State.ArmButton(context.OwnerPlayerId);
            return UniTask.CompletedTask;
        }
    }
}
