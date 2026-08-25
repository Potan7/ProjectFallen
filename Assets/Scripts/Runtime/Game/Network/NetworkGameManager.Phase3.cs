using System;
using FishNet.Connection;
using FishNet.Object;
using Runtime.Game.Card;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager
    {
        private Phase3CardStateService _phase3CardState;
        public event Action MenuOpenApproved;

        [Inject]
        public void ConstructPhase3(Phase3CardStateService phase3CardState)
        {
            _phase3CardState = phase3CardState;
        }

        public bool RequestMenuOpen()
        {
            if (!IsClientInitialized)
                return false;

            CmdRequestMenuOpen();
            return true;
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestMenuOpen(NetworkConnection caller = null)
        {
            if (caller is not { IsValid: true })
                return;

            if (!ServerTriggerToiletGhost(caller))
                TargetApproveMenuOpen(caller);
        }

        [TargetRpc]
        private void TargetApproveMenuOpen(NetworkConnection target)
        {
            MenuOpenApproved?.Invoke();
        }

        [Server]
        public bool ServerTriggerToiletGhost(NetworkConnection target)
        {
            if (target is not { IsValid: true } ||
                _phase3CardState == null ||
                !_phase3CardState.TryTriggerToiletGhost(out int ownerPlayerId))
            {
                return false;
            }

            TargetTriggerToiletGhost(target, ownerPlayerId);
            return true;
        }

        [TargetRpc]
        private void TargetTriggerToiletGhost(
            NetworkConnection target,
            int ownerPlayerId)
        {
            _stateBridge?.ApplyToiletGhostTriggered(ownerPlayerId);
        }
    }
}
