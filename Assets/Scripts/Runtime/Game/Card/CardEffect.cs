using Cysharp.Threading.Tasks;

namespace Runtime.Game.Card
{
    public readonly struct CardRuleContext
    {
        public readonly CardRuleRequest Request;
        public readonly CardRuleServices Services;
        public readonly GameplayResolutionOutput Output;
        public readonly TrapTriggerPayload TriggerPayload;

        public int OwnerPlayerId => Request.OwnerPlayerId;
        public int SelectedPlayerId => Request.Selection.PlayerId;
        public int SelectedTileIndex => Request.Selection.TileIndex;
        public CardData SourceCard => Request.SourceCard;

        public CardRuleContext(
            in CardRuleRequest request,
            CardRuleServices services,
            GameplayResolutionOutput output,
            TrapTriggerPayload triggerPayload = null)
        {
            Request = request;
            Services = services;
            Output = output;
            TriggerPayload = triggerPayload;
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
            SelectBoardTile,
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
