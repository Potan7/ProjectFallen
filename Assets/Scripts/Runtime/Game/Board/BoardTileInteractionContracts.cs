namespace Runtime.Game.Board
{
    public readonly struct BoardTileSelection
    {
        public int PlayerId { get; }
        public int TileIndex { get; }

        public BoardTileSelection(int playerId, int tileIndex)
        {
            PlayerId = playerId;
            TileIndex = tileIndex;
        }
    }

    public interface IBoardTileClickHandler
    {
        void HandleTileClick(TileObject tile);
    }

    public interface IBoardTargetSelectionHandler
    {
        bool IsPlayerSelectionActive { get; }
        bool IsTileSelectionActive { get; }

        void PreparePlayerSelection(int playerId);
        void PrepareTileSelection(int playerId, int tileIndex);
    }
}
