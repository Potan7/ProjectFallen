using System.Collections.Generic;
using Runtime.Serialization;

namespace Runtime.Card
{
    public sealed class CardResolutionOutput
    {
        private readonly List<PlayerMovementData> _movements = new();

        public IReadOnlyList<PlayerMovementData> Movements => _movements;

        public void AddMovement(in PlayerMovementData movement)
        {
            _movements.Add(movement);
        }
    }
}
