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

        [SerializeField] private string drawPoolId = CardPoolIds.EffectDraw;
        [SerializeField] private bool useDraft;
        [Min(2)]
        [SerializeField] private int draftCandidateCount = 3;

        public DrawCardEffect() { }
        public DrawCardEffect(int count, string pool, bool draft, int candidates)
        {
            drawCount = count;
            drawPoolId = pool;
            useDraft = draft;
            draftCandidateCount = candidates;
        }

        public override async UniTask ExecuteAsync(
            CardRuleContext context,
            int targetPlayerId)
        {
            if (!context.Services.Players.TryGet(targetPlayerId, out NetworkPlayer targetPlayer))
            {
                Debug.LogWarning($"[DrawCardEffect] Target player not found. PlayerId: {targetPlayerId}");
                return;
            }

            for (int i = 0; i < drawCount; i++)
            {
                string namespaceId;
                if (useDraft)
                {
                    namespaceId = await context.Services.Drafts.SelectCardAsync(
                        targetPlayerId,
                        drawPoolId,
                        draftCandidateCount);
                }
                else if (!context.Services.Cards.TryDrawCard(
                             drawPoolId,
                             out namespaceId))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(namespaceId))
                    targetPlayer.ServerAddCard(namespaceId);
            }
        }
    }
}
