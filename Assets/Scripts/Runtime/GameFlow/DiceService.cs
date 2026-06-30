using UnityEngine;

namespace ProjectFallen.Runtime.GameFlow
{
    /// <summary>
    /// IDiceService의 실구현 클래스. 
    /// VContainer를 통해 싱글톤으로 관리되며, 네트워크 라이브러리에 의존적이지 않아 독립적인 단위 테스트가 가능합니다.
    /// </summary>
    public class DiceService : IDiceService
    {
        /// <summary>
        /// 주사위를 굴려 1부터 6 사이의 랜덤한 정수를 반환합니다.
        /// </summary>
        public int RollDice()
        {
            // UnityEngine.Random.Range(int min, int max)는 max 미만의 값을 반환하므로, 
            // 1부터 6까지의 눈을 얻기 위해 max값은 7로 설정합니다.
            return Random.Range(1, 7);
        }

        /// <summary>
        /// 주사위 값이 정상적인 범위 내인지 검증합니다.
        /// </summary>
        public bool ValidateRoll(int rolledValue)
        {
            // 주사위의 결과값은 오직 1부터 6 사이여야 신뢰할 수 있습니다.
            return rolledValue is >= 1 and <= 6;
        }
    }
}
