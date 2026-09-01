using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Runtime.Game.Card
{
    /// <summary>
    /// 서버 권한으로 카드의 조건, 대상 선택, 효과 실행을 처리합니다.
    /// </summary>
    public sealed class CardEffectResolver : ICardEffectResolver
    {
        private readonly CardRuleServices _services;

        public CardEffectResolver(CardRuleServices services)
        {
            _services = services;
        }

        public bool CanPlayCard(int ownerPlayerId, in CardUseSelection selection, CardData cardData)
        {
            // 카운터는 일반 턴 사용이 아니라 대응 창의 responseConditions로만 판정합니다.
            if (cardData == null || cardData.cardType == CardType.Counter)
                return false;

            var context = CreateContext(ownerPlayerId, selection, cardData);
            return AreConditionsSatisfied(context, cardData) &&
                   IsCardConfigurationValid(context, cardData);
        }

        public async UniTask<CardResolutionResult> PlayCardAsync(
            int ownerPlayerId,
            CardUseSelection selection,
            CardData cardData)
        {
            var output = new CardResolutionOutput();
            if (cardData == null)
                return new CardResolutionResult(false, output);

            var context = CreateContext(ownerPlayerId, selection, cardData, output);
            if (!AreConditionsSatisfied(context, cardData) ||
                !IsCardConfigurationValid(context, cardData))
            {
                Debug.LogWarning($"[CardEffectResolver] Card condition failed. NamespaceId: {cardData.namespaceId}, Owner: {ownerPlayerId}");
                return new CardResolutionResult(false, output);
            }

            int targetPlayerId = cardData.targetSelector != null
                ? cardData.targetSelector.SelectTargetPlayerId(context)
                : ownerPlayerId;

            for (int i = 0; i < cardData.useEffects.Count; i++)
            {
                CardEffect effect = cardData.useEffects[i];
                if (effect == null)
                    continue;

                await effect.ExecuteAsync(context, targetPlayerId);
            }

            return new CardResolutionResult(true, output);
        }

        public void PushInterruptCard(int interruptPlayerId, CardData interruptCardData)
        {
            Debug.Log("[CardEffectResolver] Counter card flow is not implemented in the prototype rule system yet.");
        }

        private CardRuleContext CreateContext(
            int ownerPlayerId,
            in CardUseSelection selection,
            CardData cardData,
            GameplayResolutionOutput output = null)
        {
            var request = new CardRuleRequest(ownerPlayerId, selection, cardData);
            return new CardRuleContext(request, _services, output ?? new GameplayResolutionOutput());
        }

        private static bool AreConditionsSatisfied(in CardRuleContext context, CardData cardData)
        {
            if (cardData.useConditions == null || cardData.useConditions.Count == 0)
                return true;

            for (int i = 0; i < cardData.useConditions.Count; i++)
            {
                CardCondition condition = cardData.useConditions[i];
                if (condition != null && !condition.IsSatisfied(context))
                    return false;
            }

            return true;
        }

        private static bool IsCardConfigurationValid(in CardRuleContext context, CardData cardData)
        {
            // 자체 지연 발동 로직을 쓰는 함정은 일반 효과처럼 설치됩니다.
            if (cardData.cardType != CardType.Trap || !ContainsArmTrapEffect(cardData))
                return true;

            TrapDefinition definition = cardData.trapDefinition;
            if (definition?.binding == null ||
                definition.triggerCondition == null ||
                definition.activationEffects == null ||
                definition.activationEffects.Count == 0 ||
                !ContainsArmTrapEffect(cardData))
            {
                return false;
            }

            int targetPlayerId = cardData.targetSelector != null
                ? cardData.targetSelector.SelectTargetPlayerId(context)
                : context.OwnerPlayerId;

            return definition.binding.TryCreateBinding(context, targetPlayerId, out _);
        }

        private static bool ContainsArmTrapEffect(CardData cardData)
        {
            if (cardData.useEffects == null)
                return false;

            for (int i = 0; i < cardData.useEffects.Count; i++)
            {
                if (cardData.useEffects[i] is ArmTrapEffect)
                    return true;
            }

            return false;
        }
    }
}
