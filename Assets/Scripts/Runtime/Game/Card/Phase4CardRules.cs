using Cysharp.Threading.Tasks;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class ResolvePrisonersDilemmaEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            return context.Services.Phase4State.ResolvePrisonersDilemmaAsync(
                context.OwnerPlayerId,
                targetPlayerId,
                context.Output);
        }
    }

    [System.Serializable]
    public sealed class ArmEvenTileEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Phase4State.TryArmEvenTile(
                    context.OwnerPlayerId,
                    targetPlayerId,
                    out int tileIndex))
            {
                context.Output.AddGameLog(
                    $"[이건 짝수야] P{targetPlayerId + 1}의 {tileIndex + 1}번 칸에 " +
                    "홀짝 타일이 생겼습니다.");
            }

            return UniTask.CompletedTask;
        }
    }
}
