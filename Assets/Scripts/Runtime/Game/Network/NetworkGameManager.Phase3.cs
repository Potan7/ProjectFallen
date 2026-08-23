using FishNet.Connection;
using FishNet.Object;
using Runtime.Game.Card;
using UnityEngine.InputSystem;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager
    {
        private Phase3CardStateService _phase3CardState;

        [Inject]
        public void ConstructPhase3(Phase3CardStateService phase3CardState)
        {
            _phase3CardState = phase3CardState;
        }

        private void Update()
        {
            if (IsClientInitialized &&
                Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                CmdNotifyPauseOpened();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdNotifyPauseOpened(NetworkConnection caller = null)
        {
            if (caller is { IsValid: true })
                ServerTriggerToiletGhost();
        }

        [Server]
        public bool ServerTriggerToiletGhost()
        {
            if (_phase3CardState == null ||
                !_phase3CardState.TryTriggerToiletGhost(out int ownerPlayerId))
            {
                return false;
            }

            RpcTriggerToiletGhost(ownerPlayerId);
            return true;
        }

        [ObserversRpc]
        private void RpcTriggerToiletGhost(int ownerPlayerId)
        {
            _stateBridge?.ApplyToiletGhostTriggered(ownerPlayerId);
        }
    }
}
