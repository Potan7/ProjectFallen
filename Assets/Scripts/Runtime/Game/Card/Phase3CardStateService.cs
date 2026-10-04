using System;
using System.Collections.Generic;

namespace Runtime.Game.Card
{
    public sealed class Phase3CardStateService
    {
        private readonly List<ToiletGhostTrap> _toiletGhostTraps = new();
        private int _nextToiletGhostInstanceId = -1000000;
        public int ToiletGhostTriggerCount { get; private set; }
        public event Action<int, int, int> ToiletGhostCountChanged;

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
