using UnityEngine;

namespace Runtime.Shared
{
    public static class PlayerColors
    {
        // 최초 배정에만 사용하고, 표시할 때는 플레이어 정보에 저장된 색을 읽습니다.
        public static Color GetDefaultColor(int playerIndex) => playerIndex switch
        {
            0 => Color.red,
            1 => Color.blue,
            2 => Color.green,
            _ => Color.yellow,
        };
    }
}
