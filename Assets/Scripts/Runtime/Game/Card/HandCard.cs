namespace Runtime.Game.Card
{
    public readonly struct HandCard
    {
        public readonly int InstanceId;
        public readonly int CardId;

        public HandCard(int instanceId, int cardId)
        {
            InstanceId = instanceId;
            CardId = cardId;
        }
    }
}
