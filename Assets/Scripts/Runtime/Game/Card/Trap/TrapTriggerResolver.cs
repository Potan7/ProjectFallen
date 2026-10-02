using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.Card
{
    /// <summary>
    /// 게임 중 발생하는 이동, 주사위, 버림 등의 이벤트(체크포인트)에서 조건에 부합하는 함정을 감지하고,
    /// 발동 순서 정렬, 무효화 대응 창 호출, 발동 효과 실행을 순차적으로 중재합니다.
    /// </summary>
    public sealed class TrapTriggerResolver
    {
        private const int MaxActivationsPerCheckpoint = 32;
        private const int MaxMovementCheckpoints = 32;

        private readonly ITrapRegistry _registry;
        private readonly CardRuleServices _services;
        private readonly List<ArmedTrapInstance> _candidates = new(16);

        public TrapTriggerResolver(ITrapRegistry registry, CardRuleServices services)
        {
            _registry = registry;
            _services = services;
        }

        public async UniTask ResolveAsync(
            TrapTriggerPayload payload,
            GameplayResolutionOutput output,
            Func<ArmedTrapInstance, int, UniTask<bool>> confirmActivation = null)
        {
            if (payload == null || output == null)
                return;

            _candidates.Clear();
            _registry.CollectCandidates(payload, _candidates);
            var candidates = _candidates;
            if (payload is PlayerLandedTriggerPayload landed)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].Binding.Kind == TrapBindingKind.BoardTile)
                    {
                        landed.LandedTileTrap = candidates[i];
                        break;
                    }
                }
            }
            candidates.Sort(CompareActivationOrder);

            int activationCount = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                ArmedTrapInstance trap = candidates[i];
                TrapDefinition definition = trap.Definition;
                if (definition?.triggerCondition == null ||
                    !definition.triggerCondition.IsSatisfied(trap, payload))
                {
                    continue;
                }

                if (++activationCount > MaxActivationsPerCheckpoint)
                {
                    Debug.LogError("[TrapTriggerResolver] Trap activation limit reached for one checkpoint.");
                    break;
                }

                _registry.ConsumeForActivation(trap);
                if (trap.RemainingActivations <= 0)
                    output.AddConsumedTrap(trap);

                // 함정은 소모하되 대응으로 무효화되면 실제 효과만 실행하지 않습니다.
                if (confirmActivation != null &&
                    !await confirmActivation(trap, payload.SubjectPlayerId))
                {
                    continue;
                }

                var selection = new CardUseSelection(payload.SubjectPlayerId);
                var request = new CardRuleRequest(trap.OwnerPlayerId, selection, trap.SourceCard);
                var context = new CardRuleContext(request, _services, output, payload);

                List<CardEffect> effects = definition.activationEffects;
                if (effects == null)
                    continue;

                for (int effectIndex = 0; effectIndex < effects.Count; effectIndex++)
                {
                    CardEffect effect = effects[effectIndex];
                    if (effect != null)
                        await effect.ExecuteAsync(context, payload.SubjectPlayerId);
                }
            }
        }

        public async UniTask ResolveDiscardCheckpointsAsync(
            GameplayResolutionOutput output,
            Func<ArmedTrapInstance, int, UniTask<bool>> confirmActivation = null)
        {
            if (output == null)
                return;

            int discardIndex = 0;
            while (discardIndex < output.DiscardEvents.Count)
            {
                if (discardIndex >= MaxMovementCheckpoints)
                {
                    Debug.LogError("[TrapTriggerResolver] Discard trap chain limit reached.");
                    break;
                }

                await ResolveAsync(
                    output.DiscardEvents[discardIndex++],
                    output,
                    confirmActivation);
            }
        }

        /// <summary>
        /// 이동 큐에 쌓인 각 이동 단계(도착 연출 -> 타일 함정 체크 -> Phase 4 짝수 타일 체크 -> 보드 슬롯 효과)를
        /// 연쇄적으로 안전하게 해결합니다.
        /// </summary>
        public async UniTask ResolveMovementCheckpointsAsync(
            GameplayResolutionOutput output,
            Func<ArmedTrapInstance, int, UniTask<bool>> confirmActivation = null,
            Func<PlayerMovementData, UniTask> presentMovement = null,
            Func<PlayerMovementData, UniTask> resolveBoardSlot = null)
        {
            if (output == null)
                return;

            int movementIndex = 0;
            while (movementIndex < output.Movements.Count)
            {
                if (movementIndex >= MaxMovementCheckpoints)
                {
                    Debug.LogError("[TrapTriggerResolver] Movement trap chain limit reached.");
                    break;
                }

                PlayerMovementData movement = output.Movements[movementIndex++];
                // 도착 연출이 끝난 뒤 해당 칸의 함정 발동과 대응창을 시작합니다.
                if (presentMovement != null && !movement.SkipPresentation)
                    await presentMovement(movement);
                // 전진 시도만 연출하고 제자리로 돌아오면 도착 효과를 재발동하지 않습니다.
                if (movement.SkipArrival)
                    continue;

                await ResolveAsync(
                    new PlayerLandedTriggerPayload(movement.PlayerId, movement.ToIndex),
                    output,
                    confirmActivation);

                bool resolvedEvenTile = await _services.Phase4State.TryResolveEvenTileAsync(
                    movement.PlayerId,
                    movement.ToIndex,
                    output);
                if (!resolvedEvenTile && resolveBoardSlot != null)
                    await resolveBoardSlot(movement);
            }
        }

        private static int CompareActivationOrder(ArmedTrapInstance left, ArmedTrapInstance right)
        {
            int priorityComparison = right.Definition.priority.CompareTo(left.Definition.priority);
            return priorityComparison != 0
                ? priorityComparison
                : left.ArmedOrder.CompareTo(right.ArmedOrder);
        }
    }
}
