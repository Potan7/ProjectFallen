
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
}
