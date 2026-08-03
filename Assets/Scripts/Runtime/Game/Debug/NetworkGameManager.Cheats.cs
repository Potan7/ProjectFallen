#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using FishNet.Object;
using Runtime.Game.Card;
using Runtime.Game.Debugging;
using Runtime.Shared;
using VContainer;
#endif

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private ServerCheatCommandService _serverCheatCommandService;
        private NetworkSession _cheatNetworkSession;

        [Inject]
        public void ConstructCheats(
            ServerCheatCommandService serverCheatCommandService,
            NetworkSession networkSession)
        {
            _serverCheatCommandService = serverCheatCommandService;
            _cheatNetworkSession = networkSession;
        }

        public bool RequestDebugDiceRollFromLocalPlayer(int forcedDiceResult)
        {
            if (!IsClientInitialized || forcedDiceResult is < 1 or > 6)
                return false;

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (localPlayerId < 0)
                return false;

            CmdRequestDebugRollDice(localPlayerId, forcedDiceResult);
            return true;
        }

        public bool RequestDebugGiveCardToLocalPlayer(string namespaceId)
        {
            if (!IsClientInitialized || string.IsNullOrWhiteSpace(namespaceId))
                return false;

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (localPlayerId < 0)
                return false;

            ulong networkCardId =
                CardNetworkIdUtility.Create(namespaceId).Value;
            CmdRequestDebugGiveCard(localPlayerId, networkCardId);
            return true;
        }

        public bool RequestDebugMovePlayer(int destination, int playerId)
        {
            if (!IsClientInitialized || destination < 0)
                return false;

            int targetPlayerId =
                playerId >= 0 ? playerId : _localPlayerContext.CurrentPlayerId;
            if (targetPlayerId < 0)
                return false;

            CmdRequestDebugMovePlayer(targetPlayerId, destination);
            return true;
        }

        public bool TryDebugSwitchLocalPlayer(int playerId)
        {
            return IsClientInitialized &&
                   _cheatNetworkSession.Mode == GameSessionMode.LocalHotseat &&
                   _localPlayerContext.TrySelectControlledPlayer(playerId);
        }

        public PlayerInfo[] GetDebugPlayerInfos()
        {
            return _cheatNetworkSession.PlayerInfos ?? Array.Empty<PlayerInfo>();
        }

        public int DebugActivePlayerId => _localPlayerContext.CurrentPlayerId;
        public int DebugCurrentTurnPlayerId => _syncCurrentPlayerId.Value;

        public bool CanDebugControlPlayer(int playerId)
        {
            return _localPlayerContext.CanControl(playerId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDebugRollDice(
            int playerId,
            int forcedDiceResult,
            NetworkConnection caller = null)
        {
            _serverCheatCommandService
                .HandleForcedRollAsync(
                    caller,
                    playerId,
                    forcedDiceResult,
                    ServerManager.Clients.Count,
                    this,
                    this)
                .Forget();
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDebugGiveCard(
            int playerId,
            ulong networkCardId,
            NetworkConnection caller = null)
        {
            _serverCheatCommandService.HandleGiveCard(
                caller,
                playerId,
                networkCardId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDebugMovePlayer(
            int playerId,
            int destination,
            NetworkConnection caller = null)
        {
            _serverCheatCommandService
                .HandleMoveAsync(
                    caller,
                    playerId,
                    destination,
                    ServerManager.Clients.Count,
                    this,
                    this)
                .Forget();
        }
#endif
    }
}
