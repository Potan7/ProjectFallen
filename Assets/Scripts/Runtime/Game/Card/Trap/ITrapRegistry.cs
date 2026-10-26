using System.Collections.Generic;

namespace Runtime.Game.Card
{
    public readonly struct TrapNeutralizationRecord
    {
        public CardData TrapCard { get; }
        public int NeutralizedByPlayerId { get; }

        public TrapNeutralizationRecord(CardData trapCard, int neutralizedByPlayerId)
        {
            TrapCard = trapCard;
            NeutralizedByPlayerId = neutralizedByPlayerId;
        }
    }

    public interface ITrapRegistry
    {
        bool TryArm(
            int ownerPlayerId,
            int targetPlayerId,
            CardData sourceCard,
            in TrapBinding binding,
            out ArmedTrapInstance trap);

        void CollectCandidates(TrapTriggerPayload payload, List<ArmedTrapInstance> results);
        void ConsumeForActivation(ArmedTrapInstance trap);
        void PreserveNextActivation(ArmedTrapInstance trap);
        void RecordNeutralized(int ownerPlayerId, CardData trapCard, int neutralizedByPlayerId);
        bool TryGetLastNeutralized(int ownerPlayerId, out TrapNeutralizationRecord record);
        void Clear();
        void CollectAll(List<ArmedTrapInstance> results);
    }
}
