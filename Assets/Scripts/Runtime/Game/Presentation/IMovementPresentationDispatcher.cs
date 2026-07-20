using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Presentation
{
    public interface IMovementPresentationDispatcher
    {
        UniTask DispatchAsync(
            PlayerMovementData movement,
            int requiredClientCount,
            INetworkMovementBroadcaster broadcaster,
            CancellationToken cancellationToken = default);
    }
}
