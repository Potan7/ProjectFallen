using System;
using System.Collections.Generic;
using UnityEngine;

namespace Runtime.Game.Card
{
    public enum TrapConsumePolicy
    {
        Never,
        OnActivation,
    }

    [Serializable]
    public sealed class TrapDefinition
    {
        [SerializeReference]
        public TrapBindingDefinition binding = new SelectedPlayerTrapBinding();

        [SerializeReference]
        public TrapTriggerCondition triggerCondition;

        [SerializeReference]
        public List<CardEffect> activationEffects = new();

        public TrapConsumePolicy consumePolicy = TrapConsumePolicy.OnActivation;

        [Min(1)]
        public int activationCount = 1;

        public int priority;
    }

    [Serializable]
    public abstract class TrapBindingDefinition
    {
        public abstract bool TryCreateBinding(
            in CardRuleContext context,
            int targetPlayerId,
            out TrapBinding binding);
    }

    [Serializable]
    public abstract class TrapTriggerCondition
    {
        public abstract bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload);
    }
}
