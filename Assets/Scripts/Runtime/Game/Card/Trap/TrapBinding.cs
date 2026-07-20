namespace Runtime.Game.Card
{
    public enum TrapBindingKind
    {
        BoardTile,
        Player,
    }

    public readonly struct TrapBinding
    {
        public TrapBindingKind Kind { get; }
        public int PlayerId { get; }
        public int TileIndex { get; }

        private TrapBinding(TrapBindingKind kind, int playerId, int tileIndex)
        {
            Kind = kind;
            PlayerId = playerId;
            TileIndex = tileIndex;
        }

        public static TrapBinding ForBoardTile(int playerId, int tileIndex)
        {
            return new TrapBinding(TrapBindingKind.BoardTile, playerId, tileIndex);
        }

        public static TrapBinding ForPlayer(int playerId)
        {
            return new TrapBinding(TrapBindingKind.Player, playerId, -1);
        }
    }
}
