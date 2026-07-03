using Runtime.Serialization;

namespace Runtime.Network
{
    public interface INetworkMovementBroadcaster
    {
        void BroadcastMovementPresentation(PlayerMovementData data);
    }
}
