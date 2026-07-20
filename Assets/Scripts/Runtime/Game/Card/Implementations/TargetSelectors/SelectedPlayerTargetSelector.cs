
namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class SelectedPlayerTargetSelector : CardTargetSelector
    {
        public override CardTargetSelectionMode SelectionMode => CardTargetSelectionMode.SelectPlayer;
        
        public override int SelectTargetPlayerId(in CardRuleContext context)
        {
            return context.SelectedPlayerId;
        }
    }
}
