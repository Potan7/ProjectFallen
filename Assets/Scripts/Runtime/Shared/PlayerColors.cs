using System;
using UnityEngine;

namespace Runtime.Shared
{
    public static class PlayerColors
    {
        public const int Count = 16;
        private static readonly Color[] Palette =
        {
            Color.red, Color.blue, Color.green, Color.yellow,
            new(1f, 0.5f, 0f), new(0.6f, 0.25f, 0.85f), new(1f, 0.35f, 0.65f), new(0f, 0.8f, 0.9f),
            new(0f, 0.55f, 0.45f), new(0.55f, 0.85f, 0.1f), new(0.15f, 0.25f, 0.6f), new(0.55f, 0.3f, 0.15f),
            new(0.8f, 0.6f, 0.1f), new(1f, 0.4f, 0.3f), new(0.5f, 0.5f, 0.5f), new(0.12f, 0.12f, 0.12f),
        };
        private static readonly string[] Names =
        {
            "빨강", "파랑", "초록", "노랑", "주황", "보라", "분홍", "하늘",
            "청록", "연두", "남색", "갈색", "금색", "코랄", "회색", "검정",
        };
        public static bool IsValidIndex(int index) => index >= 0 && index < Count;
        public static Color GetColor(int index)
        {
            if (!IsValidIndex(index)) throw new ArgumentOutOfRangeException(nameof(index));
            return Palette[index];
        }
        public static string GetName(int index)
        {
            if (!IsValidIndex(index)) throw new ArgumentOutOfRangeException(nameof(index));
            return Names[index];
        }
        public static int IndexOf(Color color)
        {
            for (int i = 0; i < Count; i++)
                if (Palette[i] == color) return i;
            return -1;
        }
        // 기본값도 저장 후에는 플레이어 정보에서 읽습니다.
        public static Color GetDefaultColor(int playerIndex) => GetColor(Mathf.Clamp(playerIndex, 0, Count - 1));
    }
}