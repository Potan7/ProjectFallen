using System;
using System.Collections.Generic;

namespace Runtime.Game.GameFlow
{
    public enum PlayerStatistic
    {
        ForwardDistance,
        BackwardDistance,
        CardsUsed,
        EmotesUsed,
    }

    public struct PlayerStatisticsData
    {
        public int PlayerId;
        public int ForwardDistance;
        public int BackwardDistance;
        public int CardsUsed;
        public int EmotesUsed;

        public PlayerStatisticsData(
            int playerId,
            int forwardDistance,
            int backwardDistance,
            int cardsUsed,
            int emotesUsed)
        {
            PlayerId = playerId;
            ForwardDistance = forwardDistance;
            BackwardDistance = backwardDistance;
            CardsUsed = cardsUsed;
            EmotesUsed = emotesUsed;
        }
    }

    // 서버에서만 값을 결정하고 변경된 스냅샷을 클라이언트 동기화에 전달합니다.
    public sealed class PlayerStatisticsService
    {
        private readonly Dictionary<int, Dictionary<PlayerStatistic, int>> _values = new();

        public event Action<PlayerStatisticsData> Changed;

        public int Get(int playerId, PlayerStatistic statistic)
        {
            return _values.TryGetValue(playerId, out Dictionary<PlayerStatistic, int> playerValues) &&
                   playerValues.TryGetValue(statistic, out int value)
                ? value
                : 0;
        }

        public void Increment(int playerId, PlayerStatistic statistic, int amount = 1)
        {
            if (amount <= 0)
                return;

            if (!_values.TryGetValue(playerId, out Dictionary<PlayerStatistic, int> playerValues))
            {
                playerValues = new Dictionary<PlayerStatistic, int>();
                _values.Add(playerId, playerValues);
            }

            playerValues.TryGetValue(statistic, out int current);
            playerValues[statistic] = current + amount;
            Changed?.Invoke(GetSnapshot(playerId));
        }

        public PlayerStatisticsData GetSnapshot(int playerId)
        {
            return new PlayerStatisticsData(
                playerId,
                Get(playerId, PlayerStatistic.ForwardDistance),
                Get(playerId, PlayerStatistic.BackwardDistance),
                Get(playerId, PlayerStatistic.CardsUsed),
                Get(playerId, PlayerStatistic.EmotesUsed));
        }

        public PlayerStatisticsData[] CreateSnapshot(IReadOnlyList<int> playerIds)
        {
            var snapshot = new PlayerStatisticsData[playerIds.Count];
            for (int i = 0; i < playerIds.Count; i++)
                snapshot[i] = GetSnapshot(playerIds[i]);
            return snapshot;
        }

        public void RecordMovement(int playerId, int fromIndex, int toIndex)
        {
            int distance = toIndex - fromIndex;
            if (distance > 0)
                Increment(playerId, PlayerStatistic.ForwardDistance, distance);
            else if (distance < 0)
                Increment(playerId, PlayerStatistic.BackwardDistance, -distance);
        }

        public void Clear()
        {
            _values.Clear();
        }
    }
}
