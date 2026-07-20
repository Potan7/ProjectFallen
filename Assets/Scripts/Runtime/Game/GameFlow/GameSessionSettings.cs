namespace Runtime.Game.GameFlow
{
    public sealed class GameSessionSettings
    {
        public GameSessionSettings(int minimumPlayerCount)
        {
            MinimumPlayerCount = minimumPlayerCount;
        }

        public int MinimumPlayerCount { get; }
    }
}
