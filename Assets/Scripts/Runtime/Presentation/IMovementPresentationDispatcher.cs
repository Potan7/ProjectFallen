using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Network;
using Runtime.Serialization;

namespace Runtime.Presentation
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
