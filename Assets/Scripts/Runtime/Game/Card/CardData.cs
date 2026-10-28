using UnityEngine;
using System;
using System.Collections.Generic;
using Runtime.Game.Card.ResponseCore;

namespace Runtime.Game.Card
{
    public static class CardPoolIds
    {
        public const string TurnDraft = "turn_draft";
        public const string EffectDraw = "effect_draw";
        public const string WildOnly = "wild_only";
    }

    public enum CardType
    {
        Normal,
        Trap,
        Counter,
        Wild,
    }

    public enum ActionCardLimitBehavior
    {
        Consume,
        Ignore,
        DisableForTurn,
    }

    public enum CardResponseTarget
    {
        CurrentCard,
        RootCard,
    }

    [Serializable]
    public class CardData
    {
        [Header("Card Data")]
        public string namespaceId;
        public string category;
        public List<string> pools = new();
        public string cardName;
        public Sprite cardImage;
        
        [TextArea(3, 10)]
        public string cardDescription;

        [TextArea(3, 10)]
        public string cardDetailedDescription;

        [TextArea(3, 10)]
        public string cardLogDescription;
        
        [Header("Card Settings")]
        public CardType cardType;
        public ActionCardLimitBehavior actionCardLimitBehavior;
        [Tooltip("카드가 성공적으로 해결되면 현재 턴의 행동 카드 한도를 이 값만큼 증감합니다. 다음 턴에 초기화됩니다.")]
        public int actionCardLimitChange;
        public bool skipCounterResponse;
        [Tooltip("사용 발표와 로그에서 실제 카드 정보를 ???로 숨깁니다.")]
        public bool concealUseAnnouncement;
        
        [Header("Use Rule")]
        [SerializeReference]
        public List<CardCondition> useConditions = new();

        [SerializeReference]
        public CardTargetSelector targetSelector = new SelfTargetSelector();

        [SerializeReference]
        public List<CardEffect> useEffects = new();

        [Header("Response Rule")]
        public CardResponseTarget responseTarget;

        [SerializeReference]
        public List<CardResponseCondition> responseConditions = new();

        [SerializeReference]
        public List<CardResponseEffect> responseEffects = new();

        [Header("Trap Rule")]
        public TrapDefinition trapDefinition = new();
    }

    public readonly struct CardResponseContext
    {
        public readonly int ResponderPlayerId;
        public readonly int CurrentEntryId;
        public readonly int CurrentPlayerId;
        public readonly CardData CurrentCard;
        public readonly CardUseSelection CurrentSelection;
        public readonly int RootEntryId;
        public readonly int RootPlayerId;
        public readonly CardData RootCard;
        public readonly CardUseSelection RootSelection;
        public readonly bool RootIsTrapTrigger;
        public readonly int ResponseTargetEntryId;
        public readonly CardUseSelection CounterSelection;

        public CardResponseContext(
            int responderPlayerId,
            int currentEntryId,
            int currentPlayerId,
            CardData currentCard,
            CardUseSelection currentSelection,
            int rootEntryId,
            int rootPlayerId,
            CardData rootCard,
            CardUseSelection rootSelection,
            int responseTargetEntryId = -1,
            CardUseSelection counterSelection = default,
            bool rootIsTrapTrigger = false)
        {
            ResponderPlayerId = responderPlayerId;
            CurrentEntryId = currentEntryId;
            CurrentPlayerId = currentPlayerId;
            CurrentCard = currentCard;
            CurrentSelection = currentSelection;
            RootEntryId = rootEntryId;
            RootPlayerId = rootPlayerId;
            RootCard = rootCard;
            RootSelection = rootSelection;
            RootIsTrapTrigger = rootIsTrapTrigger;
            ResponseTargetEntryId = responseTargetEntryId;
            CounterSelection = counterSelection;
        }
    }

    public sealed class CardResponseResolution
        : ResponseStackResolution<CardUseSelection>
    {
    }

    [Serializable]
    public abstract class CardResponseCondition
    {
        public abstract bool IsSatisfied(in CardResponseContext context);
    }

    [Serializable]
    public abstract class CardResponseEffect
    {
        public abstract void Apply(
            in CardResponseContext context,
            CardResponseResolution resolution);
    }

    [Serializable]
    public sealed class AnyCardResponseCondition : CardResponseCondition
    {
        public override bool IsSatisfied(in CardResponseContext context)
        {
            return context.CurrentCard != null;
        }
    }

    [Serializable]
    public sealed class RootCardTargetsResponderCondition : CardResponseCondition
    {
        public override bool IsSatisfied(in CardResponseContext context)
        {
            return context.RootCard != null &&
                   context.RootSelection.TileIndex < 0 &&
                   context.RootSelection.PlayerId == context.ResponderPlayerId;
        }
    }

    [Serializable]
    public sealed class RootIsTrapTriggerCondition : CardResponseCondition
    {
        public override bool IsSatisfied(in CardResponseContext context)
        {
            return context.RootIsTrapTrigger;
        }
    }

    [Serializable]
    public sealed class CancelCardResponseEffect : CardResponseEffect
    {
        public override void Apply(
            in CardResponseContext context,
            CardResponseResolution resolution)
        {
            // 지정된 스택 카드만 무효화하여 그 카드가 만든 변경도 함께 사라지게 합니다.
            resolution.Cancel(context.ResponseTargetEntryId);
        }
    }

    [Serializable]
    public sealed class RedirectCardResponseEffect : CardResponseEffect
    {
        public override void Apply(
            in CardResponseContext context,
            CardResponseResolution resolution)
        {
            resolution.Redirect(
                context.ResponseTargetEntryId,
                context.CounterSelection);
        }
    }

    public static class CardResponseRules
    {
        private static readonly CardData ConcealedContextCard = new();

        public static bool CanRespond(
            CardData counterCard,
            in CardResponseContext context,
            bool currentCardConcealed = false,
            bool rootCardConcealed = false)
        {
            if (counterCard == null ||
                counterCard.cardType != CardType.Counter ||
                counterCard.responseConditions == null ||
                counterCard.responseConditions.Count == 0 ||
                counterCard.responseEffects == null ||
                counterCard.responseEffects.Count == 0)
            {
                return false;
            }

            bool targetConcealed = counterCard.responseTarget == CardResponseTarget.RootCard
                ? rootCardConcealed
                : currentCardConcealed;
            if (targetConcealed && !CancelsCard(counterCard))
                return false;

            CardResponseContext evaluatedContext = context;
            if (currentCardConcealed || rootCardConcealed)
            {
                evaluatedContext = new CardResponseContext(
                    context.ResponderPlayerId,
                    context.CurrentEntryId,
                    context.CurrentPlayerId,
                    currentCardConcealed ? ConcealedContextCard : context.CurrentCard,
                    context.CurrentSelection,
                    context.RootEntryId,
                    context.RootPlayerId,
                    rootCardConcealed ? ConcealedContextCard : context.RootCard,
                    context.RootSelection,
                    context.ResponseTargetEntryId,
                    context.CounterSelection,
                    context.RootIsTrapTrigger);
            }

            for (int i = 0; i < counterCard.responseConditions.Count; i++)
            {
                CardResponseCondition condition = counterCard.responseConditions[i];
                if (condition == null || !condition.IsSatisfied(evaluatedContext))
                    return false;
            }

            return true;
        }

        private static bool CancelsCard(CardData card)
        {
            for (int i = 0; i < card.responseEffects.Count; i++)
            {
                if (card.responseEffects[i] is CancelCardResponseEffect)
                    return true;
            }

            return false;
        }

        public static int GetResponseTargetEntryId(
            CardData counterCard,
            in CardResponseContext context)
        {
            return counterCard.responseTarget == CardResponseTarget.RootCard
                ? context.RootEntryId
                : context.CurrentEntryId;
        }

        public static void Apply(
            CardData counterCard,
            in CardResponseContext context,
            CardResponseResolution resolution)
        {
            IReadOnlyList<CardResponseEffect> effects = counterCard.responseEffects;
            for (int i = 0; i < effects.Count; i++)
                effects[i]?.Apply(context, resolution);
        }
    }
}
