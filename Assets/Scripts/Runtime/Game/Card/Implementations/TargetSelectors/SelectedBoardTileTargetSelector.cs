

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class SelectedBoardTileTargetSelector : CardTargetSelector
    {
        public override CardTargetSelectionMode SelectionMode => CardTargetSelectionMode.SelectBoardTile;

        public override int SelectTargetPlayerId(in CardRuleContext context)
        {
            return context.SelectedPlayerId;
        }
    }
}
