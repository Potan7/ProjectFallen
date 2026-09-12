using System;

namespace Runtime.Game.Board
{
    /// <summary>
    /// 플레이어 레인과 타일 인덱스를 결합한 고유 식별 키 구조체입니다.
    /// 타일 바인딩 함정, 짝수 타일 등의 딕셔너리 키로 사용됩니다.
    /// </summary>
    public readonly struct BoardTileKey : IEquatable<BoardTileKey>
    {
        public int PlayerId { get; }
        public int TileIndex { get; }

        public BoardTileKey(int playerId, int tileIndex)
        {
            PlayerId = playerId;
            TileIndex = tileIndex;
        }

        public bool Equals(BoardTileKey other) =>
            PlayerId == other.PlayerId && TileIndex == other.TileIndex;

        public override bool Equals(object obj) => obj is BoardTileKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(PlayerId, TileIndex);

        public static bool operator ==(BoardTileKey left, BoardTileKey right) => left.Equals(right);
        public static bool operator !=(BoardTileKey left, BoardTileKey right) => !left.Equals(right);
    }
}
