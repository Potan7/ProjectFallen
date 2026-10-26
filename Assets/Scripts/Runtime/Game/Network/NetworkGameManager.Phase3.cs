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
            if (_phase3CardState != null)
            {
                _phase3CardState.ToiletGhostCountChanged -= OnToiletGhostCountChanged;
            }
            _phase3CardState = phase3CardState;
            _phase3CardState.ToiletGhostCountChanged += OnToiletGhostCountChanged;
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
            if (!CanAcceptGameInput(caller)) return;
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
                !_phase3CardState.TryTriggerToiletGhost(
                    out _,
                    out int ownerPlayerId))
            {
                return false;
            }

            TargetTriggerToiletGhost(target, ownerPlayerId);
            return true;
        }

        private void OnToiletGhostCountChanged(
            int instanceId,
            int ownerPlayerId,
            int delta)
        {
            if (!IsServerInitialized)
                return;

            if (delta > 0)
            {
                RpcUpsertTrapCard(
                    instanceId,
                    ownerPlayerId,
                    false,
                    -1,
                    -1);

                if (TryGetPlayerConnection(ownerPlayerId, out NetworkConnection owner))
                {
                    TargetUpsertTrapCard(
                        owner,
                        instanceId,
                        ownerPlayerId,
                        false,
                        -1,
                        -1,
                        "core:toilet_ghost");
                }
                return;
            }

            RpcRemoveTrapCard(
                instanceId,
                false,
                -1,
                -1,
                ownerPlayerId);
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
