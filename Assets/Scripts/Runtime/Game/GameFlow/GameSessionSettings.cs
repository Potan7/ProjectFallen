using System;

namespace Runtime.Game.GameFlow
{
    public sealed class GameSessionSettings
    {
        public const float DefaultCardResponseTimeoutSeconds = 30f;

        public GameSessionSettings(
            int minimumPlayerCount,
            float cardResponseTimeoutSeconds = DefaultCardResponseTimeoutSeconds)
        {
            MinimumPlayerCount = minimumPlayerCount;
            CardResponseTimeout = TimeSpan.FromSeconds(
                cardResponseTimeoutSeconds > 0f
                    ? Math.Max(1f, cardResponseTimeoutSeconds)
                    : DefaultCardResponseTimeoutSeconds);
        }

        public int MinimumPlayerCount { get; }
        public TimeSpan CardResponseTimeout { get; }
    }
}
