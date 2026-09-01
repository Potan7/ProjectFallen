using System;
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
        private readonly List<ToiletGhostTrap> _toiletGhostTraps = new();
        private int _nextToiletGhostInstanceId = -1000000;

        public int ActivePopstarCount => _popstarTurnsByCaster.Count;
        public int ToiletGhostTriggerCount { get; private set; }
        public event Action<int, int, int> ToiletGhostCountChanged;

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

        public int GetPopstarFollowerDestination(
            int casterFrom,
            int casterTo,
            int followerPosition)
        {
            if (casterTo > casterFrom)
                return Mathf.Max(followerPosition, casterTo - PopstarRadius);

            if (casterTo < casterFrom)
                return Mathf.Min(followerPosition, casterTo + PopstarRadius);

            return followerPosition;
        }

        public void ArmToiletGhost(int ownerPlayerId)
        {
            int instanceId = _nextToiletGhostInstanceId--;
            _toiletGhostTraps.Add(new ToiletGhostTrap(instanceId, ownerPlayerId));
            ToiletGhostCountChanged?.Invoke(instanceId, ownerPlayerId, 1);
        }

        public bool TryTriggerToiletGhost(
            out int instanceId,
            out int ownerPlayerId)
        {
            instanceId = 0;
            ownerPlayerId = -1;
            int selectedIndex = -1;
            for (int i = 0; i < _toiletGhostTraps.Count; i++)
            {
                ToiletGhostTrap candidate = _toiletGhostTraps[i];
                if (ownerPlayerId < 0 || candidate.OwnerPlayerId < ownerPlayerId)
                {
                    selectedIndex = i;
                    instanceId = candidate.InstanceId;
                    ownerPlayerId = candidate.OwnerPlayerId;
                }
            }

            if (ownerPlayerId < 0)
                return false;

            _toiletGhostTraps.RemoveAt(selectedIndex);
            ToiletGhostTriggerCount++;
            ToiletGhostCountChanged?.Invoke(instanceId, ownerPlayerId, -1);
            return true;
        }

        public void Clear()
        {
            _popstarTurnsByCaster.Clear();
            _toiletGhostTraps.Clear();
            _nextToiletGhostInstanceId = -1000000;
            ToiletGhostTriggerCount = 0;
        }

        private readonly struct ToiletGhostTrap
        {
            public readonly int InstanceId;
            public readonly int OwnerPlayerId;

            public ToiletGhostTrap(int instanceId, int ownerPlayerId)
            {
                InstanceId = instanceId;
                OwnerPlayerId = ownerPlayerId;
            }
        }
    }
}
