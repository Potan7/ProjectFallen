namespace Runtime.Game.Card
{
    public enum TrapBindingKind
    {
        BoardTile,
        TargetPlayer,
        Global,
    }

    public readonly struct TrapBinding
    {
        public TrapBindingKind Kind { get; }
        public int PlayerId { get; }
        public int TileIndex { get; }
        public bool IncludesOwner { get; }

        private TrapBinding(
            TrapBindingKind kind,
            int playerId,
            int tileIndex,
            bool includesOwner = true)
        {
            Kind = kind;
            PlayerId = playerId;
            TileIndex = tileIndex;
            IncludesOwner = includesOwner;
        }

        public static TrapBinding ForBoardTile(int playerId, int tileIndex)
        {
            return new TrapBinding(TrapBindingKind.BoardTile, playerId, tileIndex);
        }

        public static TrapBinding ForTargetPlayer(int playerId)
        {
            return new TrapBinding(TrapBindingKind.TargetPlayer, playerId, -1);
        }

        public static TrapBinding ForGlobal(bool includesOwner)
        {
            return new TrapBinding(TrapBindingKind.Global, -1, -1, includesOwner);
        }
    }
}
