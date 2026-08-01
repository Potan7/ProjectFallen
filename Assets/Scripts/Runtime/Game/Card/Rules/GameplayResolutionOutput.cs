using System.Collections.Generic;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    public class GameplayResolutionOutput
    {
        private readonly List<PlayerMovementData> _movements = new();
        private readonly List<ArmedTrapInstance> _armedTraps = new();
        private readonly List<ArmedTrapInstance> _consumedTraps = new();

        public IReadOnlyList<PlayerMovementData> Movements => _movements;
        public IReadOnlyList<ArmedTrapInstance> ArmedTraps => _armedTraps;
        public IReadOnlyList<ArmedTrapInstance> ConsumedTraps => _consumedTraps;

        public void AddMovement(in PlayerMovementData movement)
        {
            _movements.Add(movement);
        }

        public void AddArmedTrap(ArmedTrapInstance trap)
        {
            if (trap != null)
                _armedTraps.Add(trap);
        }

        public void AddConsumedTrap(ArmedTrapInstance trap)
        {
            if (trap != null)
                _consumedTraps.Add(trap);
        }
    }
}
