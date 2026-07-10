using Cysharp.Threading.Tasks;
using Runtime.Network;
using UnityEngine;

namespace Runtime.Card
{
    [System.Serializable]
    public sealed class DrawCardEffect : CardEffect
    {
        [Min(1)]
        [SerializeField] private int drawCount = 1;

        [SerializeField] private CardType[] drawCardTypes = { CardType.Normal };

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (!context.Services.Players.TryGet(targetPlayerId, out NetworkPlayer targetPlayer))
            {
                Debug.LogWarning($"[DrawCardEffect] Target player not found. PlayerId: {targetPlayerId}");
                return UniTask.CompletedTask;
            }

            for (int i = 0; i < drawCount; i++)
            {
                int drawnCardId = drawCardTypes == null || drawCardTypes.Length == 0
                    ? context.Services.Cards.DrawCard(CardType.Normal)
                    : context.Services.Cards.DrawCard(drawCardTypes);

                if (drawnCardId < 0)
                    continue;

                targetPlayer.ServerAddCard(drawnCardId);
            }

            return UniTask.CompletedTask;
        }
    }
}
