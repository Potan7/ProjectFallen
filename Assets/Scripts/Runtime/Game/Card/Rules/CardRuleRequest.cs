namespace Runtime.Game.Card
{
    public readonly struct CardRuleRequest
    {
        public int OwnerPlayerId { get; }
        public CardUseSelection Selection { get; }
        public CardData SourceCard { get; }

        public CardRuleRequest(int ownerPlayerId, in CardUseSelection selection, CardData sourceCard)
        {
            OwnerPlayerId = ownerPlayerId;
            Selection = selection;
            SourceCard = sourceCard;
        }
    }
}
