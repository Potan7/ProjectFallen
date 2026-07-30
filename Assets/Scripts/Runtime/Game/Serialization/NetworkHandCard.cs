using Runtime.Game.Card;

namespace Runtime.Game.Serialization
{
    public struct NetworkHandCard
    {
        public int InstanceId;
        public ulong CardHash;

        public NetworkHandCard(in HandCard handCard)
        {
            InstanceId = handCard.InstanceId;
            CardHash = CardNetworkIdUtility.Create(handCard.NamespaceId).Value;
        }
    }
}
