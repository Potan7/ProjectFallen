using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class DicePredictionTargetSelector : CardTargetSelector
    {
        public override CardTargetSelectionMode SelectionMode =>
            CardTargetSelectionMode.SelectNumber;

        public override int SelectTargetPlayerId(in CardRuleContext context)
        {
            return context.OwnerPlayerId;
        }
    }

    [System.Serializable]
    public sealed class PlayerLandedOnArmedTileTrapCondition : TrapTriggerCondition
    {
        public override bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload)
        {
            return payload is PlayerLandedTriggerPayload landed &&
                   landed.LandedTileTrap != null &&
                   trap.Binding.Kind == TrapBindingKind.TargetPlayer;
        }
    }

    [System.Serializable]
    public sealed class CardDiscardedCondition : TrapTriggerCondition
    {
        public override bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload)
        {
            return payload is CardDiscardedTriggerPayload discarded &&
                   discarded.DiscardCount > 0 &&
                   trap.Binding.Kind == TrapBindingKind.TargetPlayer;
        }
    }

    [System.Serializable]
    public sealed class ArmCantGoEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            context.Services.Phase2State.ArmCantGo(context.OwnerPlayerId, targetPlayerId);
            context.Output.AddGameLog(
                $"[히히 못가] P{context.OwnerPlayerId + 1}은(는) 두 턴을 쉬고 " +
                $"P{targetPlayerId + 1}을(를) 노립니다.");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ArmGambleEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            int prediction = context.SelectedTileIndex;
            List<int> playerIds = context.Services.Players.GetSortedPlayerIds();
            int ownerIndex = playerIds.IndexOf(context.OwnerPlayerId);
            if (prediction is < 1 or > 6 || ownerIndex < 0 || playerIds.Count < 2)
                return UniTask.CompletedTask;

            int nextPlayerId = playerIds[(ownerIndex + 1) % playerIds.Count];
            context.Services.Phase2State.ArmGamble(
                context.OwnerPlayerId,
                nextPlayerId,
                prediction);
            context.Output.AddGameLog(
                $"[일생일대의 도박] P{context.OwnerPlayerId + 1}의 예측: {prediction}");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class ReactivateLastNeutralizedTrapEffect : CardEffect
    {
        public override async UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (!context.Services.Traps.TryGetLastNeutralized(
                    context.OwnerPlayerId,
                    out TrapNeutralizationRecord record) ||
                record.TrapCard?.trapDefinition?.activationEffects == null)
            {
                context.Output.AddGameLog("[으아악 나오라고] 다시 발동할 함정이 없습니다.");
                return;
            }

            var request = new CardRuleRequest(
                context.OwnerPlayerId,
                new CardUseSelection(record.NeutralizedByPlayerId),
                record.TrapCard);
            var replayContext = new CardRuleContext(
                request,
                context.Services,
                context.Output);
            List<CardEffect> effects = record.TrapCard.trapDefinition.activationEffects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null)
                    await effects[i].ExecuteAsync(replayContext, record.NeutralizedByPlayerId);
            }

            context.Output.AddGameLog(
                $"[으아악 나오라고] {record.TrapCard.cardName}을(를) " +
                $"P{record.NeutralizedByPlayerId + 1}에게 다시 발동했습니다.");
        }
    }

    [System.Serializable]
    public sealed class PreserveAndDuplicateLandedTrapEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.TriggerPayload is not PlayerLandedTriggerPayload landed ||
                landed.LandedTileTrap == null)
            {
                return UniTask.CompletedTask;
            }

            ArmedTrapInstance sourceTrap = landed.LandedTileTrap;
            context.Services.Traps.PreserveNextActivation(sourceTrap);

            List<int> candidates = context.Services.Players.GetSortedPlayerIds();
            candidates.Remove(landed.SubjectPlayerId);
            if (candidates.Count == 0)
                return UniTask.CompletedTask;

            int copiedPlayerId = candidates[Random.Range(0, candidates.Count)];
            if (!context.Services.Players.TryGet(
                    copiedPlayerId,
                    out Network.NetworkPlayer copiedPlayer))
            {
                return UniTask.CompletedTask;
            }

            int firstTile = copiedPlayer.CurrentPosition.Value + 1;
            int lastTile = Mathf.Min(
                context.Services.Board.TrackLength - 1,
                copiedPlayer.CurrentPosition.Value + 2);
            for (int tileIndex = firstTile; tileIndex <= lastTile; tileIndex++)
            {
                TrapBinding binding = TrapBinding.ForBoardTile(copiedPlayerId, tileIndex);
                if (context.Services.Traps.TryArm(
                        sourceTrap.OwnerPlayerId,
                        copiedPlayerId,
                        sourceTrap.SourceCard,
                        binding,
                        out ArmedTrapInstance copy))
                {
                    context.Output.AddArmedTrap(copy);
                }
            }

            context.Output.AddGameLog(
                $"[수난이대] {sourceTrap.SourceCard.cardName}을(를) 유지하고 " +
                $"P{copiedPlayerId + 1}의 앞쪽 레일에 복사했습니다.");
            return UniTask.CompletedTask;
        }
    }

    [System.Serializable]
    public sealed class DiscardMatchingAllOthersEffect : CardEffect
    {
        public override UniTask ExecuteAsync(CardRuleContext context, int targetPlayerId)
        {
            if (context.TriggerPayload is not CardDiscardedTriggerPayload discarded)
                return UniTask.CompletedTask;

            List<int> playerIds = context.Services.Players.GetSortedPlayerIds();
            for (int i = 0; i < playerIds.Count; i++)
            {
                int playerId = playerIds[i];
                if (playerId == discarded.SubjectPlayerId ||
                    !context.Services.Players.TryGet(playerId, out Network.NetworkPlayer player))
                {
                    continue;
                }

                int count = player.ServerDiscardRandomCards(discarded.DiscardCount);
                context.Output.AddDiscardEvent(playerId, count);
            }

            context.Output.AddGameLog(
                $"[평등] 모든 플레이어가 최대 {discarded.DiscardCount}장씩 버립니다.");
            return UniTask.CompletedTask;
        }
    }
}
