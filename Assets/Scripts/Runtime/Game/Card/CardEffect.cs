using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using UnityEngine;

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
            SelectNumber,
            SelectDirection,
        }
        
        public abstract CardTargetSelectionMode SelectionMode { get; }
        public abstract int SelectTargetPlayerId(in CardRuleContext context);
    }

    [System.Serializable]
    public abstract class CardEffect
    {
        public abstract UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId);
    }

    [System.Serializable]
    public sealed class TeleportToCasterEffect : CardEffect
    {
        public TeleportToCasterEffect() { }
        public TeleportToCasterEffect(bool triggerTile) { triggerTileAction = triggerTile; }
        [SerializeField] private bool triggerTileAction;

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (!context.Services.Players.TryGet(
                    context.OwnerPlayerId,
                    out Network.NetworkPlayer owner))
            {
                return UniTask.CompletedTask;
            }

            if (context.Services.Movement.TryMoveTo(
                    targetPlayerId,
                    owner.CurrentPosition.Value,
                    MovementType.Teleport,
                    out PlayerMovementData movement))
            {
                // 모든 카드 이동은 함정을 검사하며, 기본 발판만 카드 설정으로 제어합니다.
                movement.TriggerBoardSlot = triggerTileAction;
                context.Output.AddMovement(movement);
            }

            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class DiscardRandomCardEffect : CardEffect
    {
        public DiscardRandomCardEffect() { }
        public DiscardRandomCardEffect(int discardCount) { count = discardCount; }
        [Min(1)]
        [SerializeField] private int count = 1;

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Players.TryGet(targetPlayerId, out Network.NetworkPlayer player))
            {
                int discardedCount = player.ServerDiscardRandomCards(count);
                context.Output.AddDiscardEvent(targetPlayerId, discardedCount);
                context.Output.AddGameLog(discardedCount > 0
                    ? $"[카드 버림] P{targetPlayerId + 1}이(가) 카드 {discardedCount}장을 버렸습니다."
                    : $"[카드 버림] P{targetPlayerId + 1}에게 버릴 카드가 없었습니다.");
            }

            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ReverseNextDiceMovementEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Players.TryGet(targetPlayerId, out Network.NetworkPlayer player))
                player.ServerSetReverseNextDiceMovement();

            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class EnableAutoDraftPickEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Players.TryGet(targetPlayerId, out Network.NetworkPlayer player))
                player.ServerSetAutoDraftPick();

            return UniTask.CompletedTask;
        }
    }
}
