namespace Runtime.Card
{
    public readonly struct CardRuleRequest
    {
        public int OwnerPlayerId { get; }
        public int SelectedPlayerId { get; }
        public CardData SourceCard { get; }

        public CardRuleRequest(int ownerPlayerId, int selectedPlayerId, CardData sourceCard)
        {
            OwnerPlayerId = ownerPlayerId;
            SelectedPlayerId = selectedPlayerId;
            SourceCard = sourceCard;
        }
    }
}
