using UnityEngine;
using System;
using System.Collections.Generic;

namespace Runtime.Game.Card
{
    public enum CardType
    {
        Normal,
        Trap,
        Counter,
        Wild,
    }

    [Serializable]
    public class CardData
    {
        [Header("Card Data")]
        public string namespaceId;
        public string category;
        public string cardName;
        public Sprite cardImage;
        
        [TextArea(3, 10)]
        public string cardDescription;
        
        [Header("Card Settings")]
        public CardType cardType;
        public bool skipCounterResponse;
        
        [Header("Use Rule")]
        [SerializeReference]
        public List<CardCondition> useConditions = new();

        [SerializeReference]
        public CardTargetSelector targetSelector = new SelfTargetSelector();

        [SerializeReference]
        public List<CardEffect> useEffects = new();

        [Header("Response Rule")]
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
        public readonly int SourcePlayerId;
        public readonly CardData SourceCard;
        public readonly CardUseSelection SourceSelection;

        public CardResponseContext(
            int responderPlayerId,
            int sourcePlayerId,
            CardData sourceCard,
            CardUseSelection sourceSelection)
        {
            ResponderPlayerId = responderPlayerId;
            SourcePlayerId = sourcePlayerId;
            SourceCard = sourceCard;
            SourceSelection = sourceSelection;
        }
    }

    public sealed class CardResponseResolution
    {
        public bool IsCancelled { get; private set; }

        public void Cancel()
        {
            IsCancelled = true;
        }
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
            return context.SourceCard != null;
        }
    }

    [Serializable]
    public sealed class CancelCardResponseEffect : CardResponseEffect
    {
        public override void Apply(
            in CardResponseContext context,
            CardResponseResolution resolution)
        {
            // 원본 카드는 소비하되 일반 카드 효과 실행만 막습니다.
            resolution.Cancel();
        }
    }

    public static class CardResponseRules
    {
        public static bool CanRespond(CardData counterCard, in CardResponseContext context)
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

            for (int i = 0; i < counterCard.responseConditions.Count; i++)
            {
                CardResponseCondition condition = counterCard.responseConditions[i];
                if (condition == null || !condition.IsSatisfied(context))
                    return false;
            }

            return true;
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
