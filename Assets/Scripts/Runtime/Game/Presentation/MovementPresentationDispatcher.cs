using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Presentation
{
    public sealed class MovementPresentationDispatcher : IMovementPresentationDispatcher
    {
        private readonly MovementPresentationCoordinator _coordinator;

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
            movement.PresentationId = _coordinator.BeginNext();
            broadcaster.BroadcastMovementPresentation(movement);
            await _coordinator.WaitForAllClientsAsync(
                movement.PresentationId,
                requiredClientCount,
                cancellationToken);
        }

    }
}
