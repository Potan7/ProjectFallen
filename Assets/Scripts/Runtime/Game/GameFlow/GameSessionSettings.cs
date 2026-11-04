using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Shared;

namespace Runtime.Game.GameFlow
{
    public sealed class GameSessionSettings : IDisposable
    {
        public const float DefaultCardResponseTimeoutSeconds = 30f;

        public GameSessionSettings(
            int minimumPlayerCount,
            float cardResponseTimeoutSeconds = DefaultCardResponseTimeoutSeconds,
            CancellationToken cancellationToken = default,
            NetworkSession session = null)
        {
            MinimumPlayerCount = minimumPlayerCount;
            _lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            CancellationToken = _lifetime.Token;
            _session = session;
            CardResponseTimeout = TimeSpan.FromSeconds(
                cardResponseTimeoutSeconds > 0f
                    ? Math.Max(1f, cardResponseTimeoutSeconds)
                    : DefaultCardResponseTimeoutSeconds);
        }

        public int MinimumPlayerCount { get; }
        public TimeSpan CardResponseTimeout { get; }
        public int TurnDraftCandidateCount => _session?.RoomSettings.TurnDraftCandidateCount ?? 3;
        public int TurnDrawCount => _session?.RoomSettings.TurnDrawCount ?? 1;
        public bool UseTurnDraft => _session?.RoomSettings.UseTurnDraft ?? true;
        public CancellationToken CancellationToken { get; }
        private readonly NetworkSession _session;
        private readonly CancellationTokenSource _lifetime;
        private bool _disposed;
        public bool IsPaused => _session?.IsWaitingForReconnect == true;
        public double GameTime => _session?.GameTime ?? UnityEngine.Time.realtimeSinceStartupAsDouble;

        public UniTask WaitUntilResumedAsync()
        {
            CancellationToken.ThrowIfCancellationRequested();
            return !IsPaused ? UniTask.CompletedTask : UniTask.WaitUntil(
                () => !IsPaused, cancellationToken: CancellationToken, cancelImmediately: true);
        }

        public UniTask DelayAsync(double seconds)
        {
            double deadline = GameTime + seconds;
            return UniTask.WaitUntil(() => !IsPaused && GameTime >= deadline,
                cancellationToken: CancellationToken, cancelImmediately: true);
        }

        public void CancelSession()
        {
            if (!_disposed) _lifetime.Cancel();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _lifetime.Cancel();
            _lifetime.Dispose();
            _disposed = true;
        }
    }
}
