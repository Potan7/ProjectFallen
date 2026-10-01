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
        private ICardDatabase _cheatCardDatabase;
        private bool _isDebugDiceScenarioRunning;

        public event Action<bool, string> DebugScenarioCompleted;
        public event Action<bool, string> DebugDiceScenarioCompleted;

        [Inject]
        public void ConstructCheats(
            ServerCheatCommandService serverCheatCommandService,
            NetworkSession networkSession,
            ICardDatabase cardDatabase)
        {
            _serverCheatCommandService = serverCheatCommandService;
            _cheatNetworkSession = networkSession;
            _cheatCardDatabase = cardDatabase;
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

            namespaceId = namespaceId.Trim();
            if (!namespaceId.Contains(':'))
                namespaceId = $"core:{namespaceId}";

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (localPlayerId < 0 ||
                !_cheatCardDatabase.TryGetNetworkCardId(
                    namespaceId,
                    out ulong networkCardId))
            {
                return false;
            }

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

        public bool RequestDebugRunCardScenario(string scenarioName)
        {
            if (!IsLocalHost || string.IsNullOrWhiteSpace(scenarioName))
                return false;

            CmdRequestDebugRunCardScenario(scenarioName.Trim());
            return true;
        }

        public bool RequestDebugDiceTestScenario()
        {
            if (!IsLocalHost)
                return false;

            CmdRequestDebugDiceTestScenario();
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

        [Server]
        public void DebugBroadcastScenarioReset()
        {
            RpcDebugResetScenarioState();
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

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDebugRunCardScenario(
            string scenarioName,
            NetworkConnection caller = null)
        {
            RunCardScenarioAsync(caller, scenarioName).Forget();
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDebugDiceTestScenario(NetworkConnection caller = null)
        {
            RunDebugDiceTestScenarioAsync(caller).Forget();
        }

        private async UniTask RunDebugDiceTestScenarioAsync(NetworkConnection caller)
        {
            if (caller is not { IsValid: true, IsLocalClient: true })
                return;

            if (_isDebugDiceScenarioRunning)
            {
                TargetDiceScenarioCompleted(caller, false, "Dice test is already running.");
                return;
            }

            _isDebugDiceScenarioRunning = true;
            try
            {
                for (int result = 1; result <= 6; result++)
                    await PlayDicePresentationAsync(result, ServerManager.Clients.Count);

                await PlayDicePresentationAsync(new[] { 1, 3, 6 }, ServerManager.Clients.Count);
                await AdjustDicePresentationAsync(4, ServerManager.Clients.Count);

                TargetDiceScenarioCompleted(
                    caller,
                    true,
                    "Dice test complete: results 1–6, three dice together, and card adjustment.");
            }
            catch (Exception exception)
            {
                TargetDiceScenarioCompleted(caller, false, $"Dice test failed: {exception.Message}");
            }
            finally
            {
                _isDebugDiceScenarioRunning = false;
            }
        }

        [TargetRpc]
        private void TargetDiceScenarioCompleted(
            NetworkConnection connection,
            bool succeeded,
            string message)
        {
            if (succeeded)
                UnityEngine.Debug.Log($"[DiceScenario] {message}");
            else
                UnityEngine.Debug.LogError($"[DiceScenario] {message}");

            DebugDiceScenarioCompleted?.Invoke(succeeded, message);
        }

        private async UniTask RunCardScenarioAsync(
            NetworkConnection caller,
            string scenarioName)
        {
            CardScenarioRunResult result =
                await _serverCheatCommandService.HandleRunCardScenarioAsync(
                    caller,
                    scenarioName,
                    ServerManager.Clients.Count,
                    this,
                    this);

            TargetCardScenarioCompleted(
                caller,
                result.Succeeded,
                result.Message);
        }

        [TargetRpc]
        private void TargetCardScenarioCompleted(
            NetworkConnection connection,
            bool succeeded,
            string message)
        {
            if (succeeded)
                UnityEngine.Debug.Log($"[CardScenario] {message}");
            else
                UnityEngine.Debug.LogError($"[CardScenario] {message}");

            DebugScenarioCompleted?.Invoke(succeeded, message);
        }

        [ObserversRpc]
        private void RpcDebugResetScenarioState()
        {
            _stateBridge.DebugResetScenarioState();
        }
#endif
    }
}
