using System;
using Runtime.Game.Presentation;
using Runtime.Game.Presentation.PlayerPiece;

namespace Runtime.Game.Board
{
    public struct PlayerBoardInfo
    {
        public int PlayerId;
        public PlayerPieceView PlayerPiece;
        public int PlayerLine;
        internal Memory<TileObject> PlayerTiles;
            
        public ReadOnlySpan<TileObject> TileSpan => PlayerTiles.Span;
            
        public static PlayerBoardInfo Empty => new PlayerBoardInfo() { PlayerId = -1, PlayerPiece = null, PlayerLine = -1, PlayerTiles = Memory<TileObject>.Empty };
        public bool IsEmpty => PlayerId == -1;
    }
}