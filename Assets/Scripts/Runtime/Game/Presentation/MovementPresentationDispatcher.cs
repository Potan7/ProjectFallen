using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Presentation
{
    public sealed class MovementPresentationDispatcher : IMovementPresentationDispatcher
    {
        private readonly MovementPresentationCoordinator _coordinator;
        private int _nextPresentationId = 1;

        public MovementPresentationDispatcher(MovementPresentationCoordinator coordinator)
        {
            _coordinator = coordinator;
        }

        public async UniTask DispatchAsync(
            PlayerMovementData movement,
            int requiredClientCount,
            INetworkMovementBroadcaster broadcaster,
            CancellationToken cancellationToken = default)
        {
            movement.PresentationId = GetNextPresentationId();
            _coordinator.Begin(movement.PresentationId);
            broadcaster.BroadcastMovementPresentation(movement);
            await _coordinator.WaitForAllClientsAsync(
                movement.PresentationId,
                requiredClientCount,
                cancellationToken);
        }

        private int GetNextPresentationId()
        {
            int id = _nextPresentationId++;
            if (_nextPresentationId <= 0)
                _nextPresentationId = 1;

            return id;
        }
    }
}
