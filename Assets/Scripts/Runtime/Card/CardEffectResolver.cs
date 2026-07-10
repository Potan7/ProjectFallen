using Cysharp.Threading.Tasks;
using Runtime.Board;
using Runtime.GameFlow;
using Runtime.Network;
using UnityEngine;

namespace Runtime.Card
{
    /// <summary>
    /// 서버 권한으로 카드의 조건, 대상 선택, 효과 실행을 처리합니다.
    /// </summary>
    public sealed class CardEffectResolver : ICardEffectResolver
    {
        private readonly CardRuleServices _services;

        public CardEffectResolver(
            IBoardService boardService,
            IGameFlowService gameFlowService,
            ICardService cardService,
            NetworkPlayerRegistry playerRegistry,
            IPlayerMovementService movementService)
        {
            _services = new CardRuleServices(
                movementService,
                cardService,
                playerRegistry,
                boardService,
                gameFlowService);
        }

        public bool CanPlayCard(int ownerPlayerId, int selectedPlayerId, CardData cardData)
        {
            if (cardData == null)
                return false;

            var context = CreateContext(ownerPlayerId, selectedPlayerId, cardData);
            return AreConditionsSatisfied(context, cardData);
        }

        public async UniTask<CardResolutionResult> PlayCardAsync(int ownerPlayerId, int selectedPlayerId, CardData cardData)
        {
            var output = new CardResolutionOutput();
            if (cardData == null)
                return new CardResolutionResult(false, output);

            var context = CreateContext(ownerPlayerId, selectedPlayerId, cardData, output);
            if (!AreConditionsSatisfied(context, cardData))
            {
                Debug.LogWarning($"[CardEffectResolver] Card condition failed. CardId: {cardData.cardId}, Owner: {ownerPlayerId}");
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
            int selectedPlayerId,
            CardData cardData,
            CardResolutionOutput output = null)
        {
            return new CardRuleContext(
                ownerPlayerId,
                selectedPlayerId,
                cardData,
                _services,
                output ?? new CardResolutionOutput());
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
    }
}
