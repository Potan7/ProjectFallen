using Cysharp.Threading.Tasks;
using Runtime.Game.Network;
using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class DrawCardEffect : CardEffect
    {
        [Min(1)]
        [SerializeField] private int drawCount = 1;

        [SerializeField] private CardType[] drawCardTypes =
        {
            CardType.Normal,
            CardType.Trap,
            CardType.Counter,
        };

        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (!context.Services.Players.TryGet(targetPlayerId, out NetworkPlayer targetPlayer))
            {
                Debug.LogWarning($"[DrawCardEffect] Target player not found. PlayerId: {targetPlayerId}");
                return UniTask.CompletedTask;
            }

            for (int i = 0; i < drawCount; i++)
            {
                if (!context.Services.Cards.TryDrawCard(
                        drawCardTypes == null || drawCardTypes.Length == 0
                            ? new[] { CardType.Normal, CardType.Trap, CardType.Counter }
                            : drawCardTypes,
                        out string namespaceId))
                {
                    continue;
                }

                targetPlayer.ServerAddCard(namespaceId);
            }

            return UniTask.CompletedTask;
        }
    }
}
