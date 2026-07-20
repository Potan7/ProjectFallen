using System.Collections.Generic;

namespace Runtime.Game.Card
{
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
        void Clear();
    }
}
