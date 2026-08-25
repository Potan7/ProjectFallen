using System.Collections.Generic;
using Runtime.Game.Network;
using UnityEngine;

namespace Runtime.Game.Card
{
    public sealed class Phase3CardStateService
    {
        private const int PopstarRadius = 3;
        private const int PopstarCasterTurns = 2;

        private readonly Dictionary<int, int> _popstarTurnsByCaster = new();
        private readonly HashSet<int> _toiletGhostOwners = new();

        public int ActivePopstarCount => _popstarTurnsByCaster.Count;
        public int ToiletGhostTriggerCount { get; private set; }

        public void ArmPopstar(int casterPlayerId)
        {
            _popstarTurnsByCaster[casterPlayerId] = PopstarCasterTurns;
        }

        public void ProcessTurnStarted(int playerId)
        {
            // 사용 턴은 세지 않고 시전자의 다음 두 턴이 시작될 때만 수명을 줄입니다.
            if (!_popstarTurnsByCaster.TryGetValue(playerId, out int turnsRemaining))
                return;

            if (turnsRemaining <= 1)
                _popstarTurnsByCaster.Remove(playerId);
            else
                _popstarTurnsByCaster[playerId] = turnsRemaining - 1;
        }

        public int ClampDestination(
            int playerId,
            int currentPosition,
            int destination,
            NetworkPlayerRegistry players)
        {
            if (destination == currentPosition)
                return destination;

            bool movingForward = destination > currentPosition;
            int boundary = movingForward ? int.MaxValue : int.MinValue;
            List<int> playerIds = players.GetSortedPlayerIds();
            for (int i = 0; i < playerIds.Count; i++)
            {
                int casterPlayerId = playerIds[i];
                if (casterPlayerId == playerId ||
                    !_popstarTurnsByCaster.ContainsKey(casterPlayerId) ||
                    !players.TryGet(casterPlayerId, out NetworkPlayer caster))
                {
                    continue;
                }

                int minimum = caster.CurrentPosition.Value - PopstarRadius;
                int maximum = caster.CurrentPosition.Value + PopstarRadius;
                if (movingForward && currentPosition <= maximum && destination >= minimum)
                    boundary = Mathf.Min(boundary, maximum);
                else if (!movingForward && currentPosition >= minimum && destination <= maximum)
                    boundary = Mathf.Max(boundary, minimum);
            }

            return movingForward
                ? Mathf.Min(destination, boundary)
                : Mathf.Max(destination, boundary);
        }

        public bool IsPopstarCaster(int playerId)
        {
            return _popstarTurnsByCaster.ContainsKey(playerId);
        }

        public bool IsInsidePopstarRadius(int casterPosition, int position)
        {
            return Mathf.Abs(position - casterPosition) <= PopstarRadius;
        }

        public void ArmToiletGhost(int ownerPlayerId)
        {
            _toiletGhostOwners.Add(ownerPlayerId);
        }

        public bool TryTriggerToiletGhost(out int ownerPlayerId)
        {
            ownerPlayerId = -1;
            foreach (int candidate in _toiletGhostOwners)
            {
                if (ownerPlayerId < 0 || candidate < ownerPlayerId)
                    ownerPlayerId = candidate;
            }

            if (ownerPlayerId < 0)
                return false;

            _toiletGhostOwners.Remove(ownerPlayerId);
            ToiletGhostTriggerCount++;
            return true;
        }

        public void Clear()
        {
            _popstarTurnsByCaster.Clear();
            _toiletGhostOwners.Clear();
            ToiletGhostTriggerCount = 0;
        }
    }
}
