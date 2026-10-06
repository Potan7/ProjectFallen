using UnityEngine;

namespace Runtime.Shared
{
    public static class PlayerColors
    {
        // 접속 ID가 아닌 로스터 순서(게임의 레인 번호)로 색을 선택합니다.
        public static Color GetColor(int playerIndex) => playerIndex switch
        {
            0 => Color.red,
            1 => Color.blue,
            2 => Color.green,
            _ => Color.yellow,
        };
    }
}
