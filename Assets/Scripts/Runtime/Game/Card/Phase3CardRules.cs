using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class CooperationReadyCondition : CardCondition
    {
        public override bool IsSatisfied(in CardRuleContext context)
        {
            List<int> playerIds = context.Services.Players.GetSortedPlayerIds();
            if (playerIds.Count < 3)
                return false;

            int holderCount = 0;
            for (int i = 0; i < playerIds.Count; i++)
            {
                if (context.Services.Players.TryGet(playerIds[i], out NetworkPlayer player) &&
                    (player.PlayerId == context.OwnerPlayerId ||
                     player.ServerHasCard(context.SourceCard.namespaceId)))
                {
                    holderCount++;
                }
            }

            return holderCount == playerIds.Count - 1;
        }
    }

    [System.Serializable]
    public sealed class ResolveCooperationEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            List<int> playerIds = context.Services.Players.GetSortedPlayerIds();
            var holders = new List<NetworkPlayer>();
            NetworkPlayer victim = null;
            for (int i = 0; i < playerIds.Count; i++)
            {
                if (!context.Services.Players.TryGet(playerIds[i], out NetworkPlayer player))
                    continue;

                // 루트 카드는 효과 실행 전에 손에서 제거되므로 시전자는 명시적으로 소지자에 포함합니다.
                bool isHolder = player.PlayerId == context.OwnerPlayerId ||
                                player.ServerHasCard(context.SourceCard.namespaceId);
                if (isHolder)
                    holders.Add(player);
                else if (victim == null)
                    victim = player;
                else
                    return UniTask.CompletedTask;
            }

            if (victim == null || holders.Count != playerIds.Count - 1)
                return UniTask.CompletedTask;

            var confiscated = new List<string>();
            victim.ServerTakeAllCards(confiscated);
            for (int i = 0; i < holders.Count; i++)
            {
                if (holders[i].PlayerId != context.OwnerPlayerId)
                    holders[i].ServerRemoveCards(context.SourceCard.namespaceId, 1);
            }

            int cardsPerHolder = confiscated.Count / holders.Count;
            int distributedCount = cardsPerHolder * holders.Count;
            for (int i = 0; i < distributedCount; i++)
                holders[i % holders.Count].ServerAddCard(confiscated[i]);

            context.Output.AddGameLog(
                $"[우리가 일하는 방식] P{victim.PlayerId + 1}의 패 {confiscated.Count}장을 " +
                $"{holders.Count}명이 나누고 {confiscated.Count - distributedCount}장을 버립니다.");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ArmPopstarEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            context.Services.RangeEffects.Add("core:popstar", context.OwnerPlayerId, 3, 2);
            context.Output.AddGameLog(
                $"[팝스타!] P{context.OwnerPlayerId + 1} 주변 3칸에 2턴 동안 이동 장막이 생겼습니다.");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class RetreatByEmoteCountEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            int emoteCount = context.Services.Statistics.Get(
                targetPlayerId,
                PlayerStatistic.EmotesUsed);
            if (emoteCount > 0 && context.Services.Movement.TryMoveBy(
                    targetPlayerId,
                    -emoteCount,
                    MovementType.WalkAndJump,
                    out PlayerMovementData movement))
            {
                movement.TriggerBoardSlot = false;
                context.Output.AddMovement(movement);
            }

            context.Output.AddGameLog(
                $"[인과응보] P{targetPlayerId + 1}의 감정표현 {emoteCount}회만큼 후퇴합니다.");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class StealRandomHostCardEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Players.TryGetHostPlayer(out NetworkPlayer host) &&
                host.PlayerId != context.OwnerPlayerId &&
                host.ServerTakeRandomCard(out string namespaceId) &&
                context.Services.Players.TryGet(context.OwnerPlayerId, out NetworkPlayer owner))
            {
                owner.ServerAddCard(namespaceId);
                context.Output.AddGameLog(
                    $"[이 게임 재미없어] P{context.OwnerPlayerId + 1}이(가) 방장에게서 카드 1장을 빼앗았습니다.");
            }

            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ArmToiletGhostEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            context.Services.Phase3State.ArmToiletGhost(context.OwnerPlayerId);
            context.Output.AddGameLog("[화장실 귀신] 누군가 메뉴를 열기를 기다립니다...");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class StealTargetPlayerCardEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.Services.Players.TryGet(targetPlayerId, out NetworkPlayer victim) &&
                context.Services.Players.TryGet(context.OwnerPlayerId, out NetworkPlayer owner) &&
                victim.PlayerId != context.OwnerPlayerId &&
                victim.ServerTransferCardTo(owner, random: true))
            {
                context.Output.AddGameLog(
                    $"[카드 강탈] P{context.OwnerPlayerId + 1}이(가) P{targetPlayerId + 1}의 손패에서 카드 1장을 빼앗았습니다.");
            }

            return UniTask.CompletedTask;
        }
    }
}
