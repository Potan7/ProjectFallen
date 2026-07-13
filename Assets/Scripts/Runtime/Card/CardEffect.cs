using Cysharp.Threading.Tasks;

namespace Runtime.Card
{
    public readonly struct CardRuleContext
    {
        public readonly CardRuleRequest Request;
        public readonly CardRuleServices Services;
        public readonly CardResolutionOutput Output;

        public int OwnerPlayerId => Request.OwnerPlayerId;
        public int SelectedPlayerId => Request.SelectedPlayerId;
        public CardData SourceCard => Request.SourceCard;

        public CardRuleContext(
            int ownerPlayerId,
            int selectedPlayerId,
            CardData sourceCard,
            CardRuleServices services,
            CardResolutionOutput output)
        {
            Request = new CardRuleRequest(ownerPlayerId, selectedPlayerId, sourceCard);
            Services = services;
            Output = output;
        }
    }

    [System.Serializable]
    public abstract class CardCondition
    {
        public abstract bool IsSatisfied(in CardRuleContext context);
    }

    [System.Serializable]
    public abstract class CardTargetSelector
    {
        public enum CardTargetSelectionMode
        {
            Self,
            SelectPlayer,
        }
        
        public abstract CardTargetSelectionMode SelectionMode { get; }
        public abstract int SelectTargetPlayerId(in CardRuleContext context);
    }

    [System.Serializable]
    public abstract class CardEffect
    {
        public abstract UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId);
    }
}
