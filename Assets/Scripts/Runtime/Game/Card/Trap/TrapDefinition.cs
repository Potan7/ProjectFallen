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

    public enum TrapVisibility
    {
        OwnerOnly,
        Public,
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

        // 비공개 함정이 기존 데이터나 누락된 설정 때문에 노출되지 않도록 안전한 값을 기본으로 둡니다.
        public TrapVisibility visibility = TrapVisibility.OwnerOnly;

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
