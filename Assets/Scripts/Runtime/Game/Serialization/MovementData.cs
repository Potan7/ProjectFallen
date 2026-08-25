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
    /// 네트워크 상에서 플레이어 이동 이벤트 연출 정보를 전달하기 위한 구조체 페이로드입니다.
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

        // 서버 해석 단계에서만 사용하며 GameplayResolutionOutput이 개별 이동으로 펼칩니다.
        [System.NonSerialized]
        internal PlayerMovementData[] AdditionalMovements;
    }
}
