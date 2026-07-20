namespace Runtime.Game.Card
{
    public sealed class ArmedTrapInstance
    {
        public int InstanceId { get; }
        public long ArmedOrder { get; }
        public int OwnerPlayerId { get; }
        public int TargetPlayerId { get; }
        public CardData SourceCard { get; }
        public TrapBinding Binding { get; }
        public int RemainingActivations { get; private set; }

        public TrapDefinition Definition => SourceCard.trapDefinition;

        public ArmedTrapInstance(
            int instanceId,
            long armedOrder,
            int ownerPlayerId,
            int targetPlayerId,
            CardData sourceCard,
            in TrapBinding binding)
        {
            InstanceId = instanceId;
            ArmedOrder = armedOrder;
            OwnerPlayerId = ownerPlayerId;
            TargetPlayerId = targetPlayerId;
            SourceCard = sourceCard;
            Binding = binding;
            RemainingActivations = sourceCard.trapDefinition.activationCount;
        }

        public bool ConsumeActivation()
        {
            if (Definition.consumePolicy == TrapConsumePolicy.Never)
                return false;

            RemainingActivations--;
            return RemainingActivations <= 0;
        }
    }
}
