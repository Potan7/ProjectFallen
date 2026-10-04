using UnityEngine;

namespace Runtime.Game.Serialization
{
    public enum PersistentCardEffectKind
    {
        MovementRange,
        CantGo,
        Gamble,
        ReverseDice,
        AutoDraft,
        Lawless,
        RedButton,
    }

    // 공개된 지속 효과만 동기화합니다. 손패와 비공개 함정은 포함하지 않습니다.
    public struct PersistentCardEffectState
    {
        public PersistentCardEffectKind Kind;
        public int PlayerId;
        public int TargetPlayerId;
        public int RemainingTurns;
        public int BlockRadius;
        public int Prediction;
        public string SourceNamespaceId;

        public string CardNamespaceId => !string.IsNullOrEmpty(SourceNamespaceId) ? SourceNamespaceId : Kind switch
        {
            PersistentCardEffectKind.CantGo => "core:cant_go_lol",
            PersistentCardEffectKind.Gamble => "core:gamble_of_lifetime",
            PersistentCardEffectKind.ReverseDice => "core:reverse_direction",
            PersistentCardEffectKind.AutoDraft => "core:no_choice",
            PersistentCardEffectKind.Lawless => "core:lawless_zone",
            PersistentCardEffectKind.RedButton => "core:big_red_button",
            _ => string.Empty,
        };

        public string StatusText => Kind switch
        {
            PersistentCardEffectKind.MovementRange => $"남은 턴: {RemainingTurns} · 앞뒤 {BlockRadius}칸",
            PersistentCardEffectKind.CantGo => $"남은 휴식: {RemainingTurns}턴 · 대상: P{TargetPlayerId + 1}",
            PersistentCardEffectKind.Gamble => $"예측: {Prediction} · 대상: P{TargetPlayerId + 1}의 다음 주사위",
            PersistentCardEffectKind.ReverseDice => "다음 주사위 이동 후 소멸",
            PersistentCardEffectKind.AutoDraft => "다음 드래프트 선택 후 소멸",
            PersistentCardEffectKind.Lawless => "매턴 손패 5장 교체 · 행동 카드 무제한",
            PersistentCardEffectKind.RedButton => $"폭발까지 {RemainingTurns}턴 · 다른 플레이어가 시작 칸에 도착하면 해제",
            _ => string.Empty,
        };

        public bool ContainsPosition(float casterPosition, float position) =>
            BlockRadius > 0 && Mathf.Abs(position - casterPosition) <= BlockRadius + 0.001f;
    }
}
