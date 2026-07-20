using Runtime.Game.Serialization;

namespace Runtime.Game.Network
{
    public interface INetworkMovementBroadcaster
    {
        void BroadcastMovementPresentation(PlayerMovementData data);
    }
}
