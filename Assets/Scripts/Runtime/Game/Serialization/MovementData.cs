namespace Runtime.Game.Serialization
{
    /// <summary>
    /// 캐릭터 말의 이동 연출 방식을 결정하는 열거형입니다.
    /// </summary>
    public enum MovementType
    {
        WalkAndJump, // 일반 주사위 점프 연출
        Teleport,    // 마법 카드, 포탈 등으로 인한 순간이동 연출
        Slide        // 함정으로 인한 뒤로 밀림 연출
    }

    /// <summary>
    /// 시전자와 함께 움직이는 대상의 서버 확정 이동 정보입니다.
    /// </summary>
    public struct FollowingMovementData
    {
        public int PlayerId;
        public int FromIndex;
        public int ToIndex;

        public float GetVisualPosition(float casterPosition, int casterDestination)
        {
            // 서버가 확정한 도착 위치의 간격을 유지하되, 범위를 벗어나기 전에는 움직이지 않습니다.
            float position = casterPosition + ToIndex - casterDestination;
            return UnityEngine.Mathf.Clamp(position,
                System.Math.Min(FromIndex, ToIndex), System.Math.Max(FromIndex, ToIndex));
        }
    }

    public struct MovementPathStep
    {
        public int ToIndex;
        public MovementType MoveType;
    }

    /// <summary>
    /// 네트워크 상에서 플레이어 이동 이벤트 연출 정보를 전달합니다.
    /// </summary>
    public struct PlayerMovementData
    {
        public int PresentationId;
        public int PlayerId;
        public int FromIndex;
        public int ToIndex;
        public MovementType MoveType;
        // 능력 이동은 명시적으로 허용한 경우에만 도착 슬롯을 연쇄 발동합니다.
        public bool TriggerBoardSlot;
        public FollowingMovementData[] FollowingMovements;
        public MovementPathStep[] Path;

        // 함께 연출한 대상도 도착 판정은 개별적으로 처리합니다.
        [System.NonSerialized]
        internal bool SkipPresentation;
        [System.NonSerialized]
        internal bool SkipArrival;

        // 서버 해석 단계에서만 사용하며 GameplayResolutionOutput이 개별 도착 판정으로 펼칩니다.
        [System.NonSerialized]
        internal PlayerMovementData[] AdditionalMovements;
    }
}
