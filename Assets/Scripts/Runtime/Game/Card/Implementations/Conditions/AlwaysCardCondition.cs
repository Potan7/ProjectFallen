
namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class AlwaysCardCondition : CardCondition
    {
        public override bool IsSatisfied(in CardRuleContext context)
        {
            return true;
        }
    }

    [System.Serializable]
    public sealed class SelectedPlayerIsOtherCondition : CardCondition
    {
        public override bool IsSatisfied(in CardRuleContext context)
        {
            return context.SelectedPlayerId >= 0 &&
                   context.SelectedPlayerId != context.OwnerPlayerId;
        }
    }
}
