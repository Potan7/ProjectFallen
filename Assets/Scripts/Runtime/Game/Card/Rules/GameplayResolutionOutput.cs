using System.Collections.Generic;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    public class GameplayResolutionOutput
    {
        private readonly List<PlayerMovementData> _movements = new();

        public IReadOnlyList<PlayerMovementData> Movements => _movements;

        public void AddMovement(in PlayerMovementData movement)
        {
            _movements.Add(movement);
        }
    }
}
