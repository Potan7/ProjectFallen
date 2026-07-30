namespace Runtime.Game.Card
{
    public readonly struct HandCard
    {
        public readonly int InstanceId;
        public readonly string NamespaceId;

        public HandCard(int instanceId, string namespaceId)
        {
            InstanceId = instanceId;
            NamespaceId = namespaceId;
        }
    }
}
