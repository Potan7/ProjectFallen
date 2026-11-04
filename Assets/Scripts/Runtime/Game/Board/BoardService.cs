using UnityEngine;

namespace Runtime.Game.Board
{
    public class BoardService : IBoardService
    {
        private readonly BoardMapSettings _settings;
        private readonly Runtime.Shared.NetworkSession _session;
        private BoardSlotDefinition[] _slots;

        public int TrackLength => _session?.RoomSettings.MapLength ?? _settings.TrackLength;
        public bool IsInitialized => _slots != null;

        public BoardService(BoardMapSettings settings, Runtime.Shared.NetworkSession session = null)
        {
            _settings = settings;
            _session = session;
        }

        public void Initialize(int seed)
        {
            var random = new System.Random(seed);
            _slots = new BoardSlotDefinition[TrackLength];
            for (int i = 0; i < _slots.Length; i++)
                _slots[i] = _settings.Select(random);

            DrawBoardSlotDefinition wildSlot = _settings.WildDrawSlot;
            if (wildSlot == null)
                return;

            // 출발부터 결승까지의 간격을 나눠 지정한 개수만 배치합니다.
            int wildCount = _session?.RoomSettings.WildTileCount ?? _settings.WildTileCount;
            for (int i = 0; i < wildCount; i++)
            {
                int tileIndex = (int)((long)(i + 1) * (_slots.Length - 1) / (wildCount + 1));
                _slots[tileIndex] = wildSlot;
            }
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
