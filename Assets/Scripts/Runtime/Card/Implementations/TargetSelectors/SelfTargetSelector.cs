namespace Runtime.Card
{
    [System.Serializable]
    public sealed class SelfTargetSelector : CardTargetSelector
    {
        public override int SelectTargetPlayerId(in CardRuleContext context)
        {
            return context.OwnerPlayerId;
        }
    }
}
