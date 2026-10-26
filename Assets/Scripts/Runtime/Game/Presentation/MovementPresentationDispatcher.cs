using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Network;
using Runtime.Game.GameFlow;
using Runtime.Game.Serialization;

namespace Runtime.Game.Presentation
{
    public sealed class MovementPresentationDispatcher : IMovementPresentationDispatcher
    {
        private readonly MovementPresentationCoordinator _coordinator;
        private readonly GameSessionSettings _sessionSettings;

        public MovementPresentationDispatcher(
            MovementPresentationCoordinator coordinator,
            GameSessionSettings sessionSettings)
        {
            _coordinator = coordinator;
            _sessionSettings = sessionSettings;
        }

        public async UniTask DispatchAsync(
            PlayerMovementData movement,
            int requiredClientCount,
            INetworkMovementBroadcaster broadcaster,
            CancellationToken cancellationToken = default)
        {
            using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, _sessionSettings.CancellationToken);
            linkedCancellation.Token.ThrowIfCancellationRequested();
            movement.PresentationId = _coordinator.BeginNext();
            broadcaster.BroadcastMovementPresentation(movement);
            await _coordinator.WaitForAllClientsAsync(
                movement.PresentationId,
                requiredClientCount,
                linkedCancellation.Token,
                // 반복 전진/당겨짐이 기존 5초보다 길어도 다음 턴이 연출을 추월하지 않습니다.
                System.Math.Max(5.0, (movement.Path?.Length ?? 0) * 0.65 + 2.0));
        }

    }
}
