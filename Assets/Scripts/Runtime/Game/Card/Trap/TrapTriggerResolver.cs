using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.Card
{
    public sealed class TrapTriggerResolver
    {
        private const int MaxActivationsPerCheckpoint = 32;
        private const int MaxMovementCheckpoints = 32;

        private readonly ITrapRegistry _registry;
        private readonly CardRuleServices _services;

        public TrapTriggerResolver(ITrapRegistry registry, CardRuleServices services)
        {
            _registry = registry;
            _services = services;
        }

        public async UniTask ResolveAsync(
            TrapTriggerPayload payload,
            GameplayResolutionOutput output)
        {
            if (payload == null || output == null)
                return;

            var candidates = new List<ArmedTrapInstance>();
            _registry.CollectCandidates(payload, candidates);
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

        public async UniTask ResolveMovementCheckpointsAsync(GameplayResolutionOutput output)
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
                await ResolveAsync(
                    new PlayerLandedTriggerPayload(movement.PlayerId, movement.ToIndex),
                    output);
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
