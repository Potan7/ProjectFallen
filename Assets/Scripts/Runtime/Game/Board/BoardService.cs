using UnityEngine;

namespace Runtime.Game.Board
{
    public class BoardService : IBoardService
    {
        private readonly BoardMapSettings _settings;
        private BoardSlotDefinition[] _slots;

        public int TrackLength => _settings.TrackLength;
        public bool IsInitialized => _slots != null;

        public BoardService(BoardMapSettings settings)
        {
            _settings = settings;
        }

        public void Initialize(int seed)
        {
            var random = new System.Random(seed);
            _slots = new BoardSlotDefinition[TrackLength];
            for (int i = 0; i < _slots.Length; i++)
                _slots[i] = _settings.Select(random);
        }

        public BoardSlotDefinition GetSlot(int tileIndex)
        {
            if (_slots == null || tileIndex < 0 || tileIndex >= _slots.Length)
                return null;

            return _slots[tileIndex];
        }
        
        public int CalculateNextPosition(int currentPosition, int diceRoll)
        {
            return CalculateMovedPosition(currentPosition, diceRoll);
        }

        public int CalculateMovedPosition(int currentPosition, int amount)
        {
            return Mathf.Clamp(currentPosition + amount, 0, TrackLength - 1);
        }

        public bool HasReachedGoal(int position)
        {
            return position >= TrackLength - 1;
        }
    }
}
