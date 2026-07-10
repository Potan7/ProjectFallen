namespace Runtime.Card
{
    [System.Serializable]
    public sealed class SelectedPlayerTargetSelector : CardTargetSelector
    {
        public override int SelectTargetPlayerId(in CardRuleContext context)
        {
            return context.SelectedPlayerId;
        }
    }
}
