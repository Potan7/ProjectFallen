namespace Runtime.Game.Card
{
    public struct CardUseSelection
    {
        public int PlayerId;
        public int TileIndex;

        public bool IsValid => PlayerId >= 0;

        public CardUseSelection(int playerId, int tileIndex = -1)
        {
            PlayerId = playerId;
            TileIndex = tileIndex;
        }

        public static CardUseSelection Invalid => new(-1, -1);
    }
}
