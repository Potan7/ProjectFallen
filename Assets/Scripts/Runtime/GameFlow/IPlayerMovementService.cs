using Runtime.Serialization;

namespace Runtime.GameFlow
{
    public interface IPlayerMovementService
    {
        bool TryMoveBy(int playerId, int amount, MovementType moveType, out PlayerMovementData movement);
        bool TryMoveTo(int playerId, int destination, MovementType moveType, out PlayerMovementData movement);
    }
}
