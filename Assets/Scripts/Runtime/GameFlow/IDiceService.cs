namespace ProjectFallen.Runtime.GameFlow
{
    /// <summary>
    /// 주사위 결과 결정 및 유효성 검증을 담당하는 서비스 인터페이스.
    /// </summary>
    public interface IDiceService
    {
        /// <summary>
        /// 서버 권한으로 무작위 주사위 값을 롤링합니다 (1~6).
        /// </summary>
        int RollDice();

        /// <summary>
        /// 클라이언트로부터 받은 주사위 값이 범위(1~6)에 맞는지 유효성을 검증합니다.
        /// </summary>
        bool ValidateRoll(int rolledValue);
    }
}
