
namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class SelfTargetSelector : CardTargetSelector
    {
        public override CardTargetSelectionMode SelectionMode => CardTargetSelectionMode.Self;
        
        public override int SelectTargetPlayerId(in CardRuleContext context)
        {
            return context.OwnerPlayerId;
        }
    }
}
