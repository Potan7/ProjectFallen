using System;
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using R3;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Presentation;
using Runtime.Game.Serialization;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed class NetworkGameManager : NetworkBehaviour, INetworkGameManager, INetworkGameStateBroadcaster, INetworkMovementBroadcaster
    {
        private readonly SyncVar<int> _syncCurrentPlayerId = new(-1);
        private readonly SyncVar<int> _syncLastDiceRolled = new(0);

        private IGameFlowService _gameFlowService;
        private MovementPresentationCoordinator _movementPresentationCoordinator;
        private NetworkGameStateBridge _stateBridge;
        private ServerGameSessionService _sessionService;
        private ServerPlayerCommandService _playerCommandService;

        private IDisposable _currentPlayerIdDisposable;

        public NetworkGameStateBridge StateBridge => _stateBridge;

        [Inject]
        public void Construct(
            IGameFlowService gameFlowService,
            MovementPresentationCoordinator movementPresentationCoordinator,
            NetworkGameStateBridge stateBridge,
            ServerGameSessionService sessionService,
            ServerPlayerCommandService playerCommandService)
        {
            _gameFlowService = gameFlowService;
            _movementPresentationCoordinator = movementPresentationCoordinator;
            _stateBridge = stateBridge;
            _sessionService = sessionService;
            _playerCommandService = playerCommandService;

            UnityEngine.Debug.Log("[NetworkGameManager] Services injected successfully.", this);
        }

        private void Awake()
        {
            _syncCurrentPlayerId.OnChange += OnCurrentPlayerChanged;
            _syncLastDiceRolled.OnChange += OnLastDiceRolledChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();

            UnityEngine.Debug.Log("[NetworkGameManager] OnStartServer called.");

            if (IsServerInitialized)
            {
                _currentPlayerIdDisposable?.Dispose();
                _currentPlayerIdDisposable = _gameFlowService.CurrentTurnPlayerId
                    .Where(id => id >= 0)
                    .Subscribe(this, (id, manager) => manager._syncCurrentPlayerId.Value = id);
            }

            ServerRegisterExistingPlayers();
            _sessionService.TryStartGame();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            UnityEngine.Debug.Log($"[NetworkGameManager] OnStartClient called. NetworkObject ObjectId: {ObjectId}, IsClientInitialized: {IsClientInitialized}");
            ConnectExistingPlayersToStateBridge();
        }

        public override void OnStopServer()
        {
            _currentPlayerIdDisposable?.Dispose();
            _currentPlayerIdDisposable = null;

            base.OnStopServer();
        }

        public void RequestRollDiceFromLocalPlayer()
        {
            int localPlayerId = ClientManager.Connection.ClientId;

            UnityEngine.Debug.Log($"[NetworkGameManager] RequestRollDiceFromLocalPlayer called. Auto-detected PlayerId: {localPlayerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}");

            if (!IsClientInitialized)
            {
                UnityEngine.Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.");
                return;
            }

            CmdRequestRollDice(localPlayerId);
        }

        public void RequestUseCardFromLocalPlayer(int cardInstanceId, CardUseSelection selection)
        {
            if (!IsClientInitialized)
                return;

            CmdRequestUseCard(cardInstanceId, selection);
        }

        public void RequestDebugDiceRollFromLocalPlayer(int forcedDiceResult)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!IsClientInitialized || forcedDiceResult is < 1 or > 6)
                return;

            CmdRequestDebugRollDice(forcedDiceResult);
#endif
        }

        [ServerRpc(RequireOwnership = false)]
        public void CmdRequestRollDice(int playerId)
        {
            _playerCommandService
                .HandleRollDiceAsync(playerId, ServerManager.Clients.Count, this, this)
                .Forget();
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestDebugRollDice(
            int forcedDiceResult,
            NetworkConnection caller = null)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _playerCommandService
                .HandleDebugRollDiceAsync(
                    caller,
                    forcedDiceResult,
                    ServerManager.Clients.Count,
                    this,
                    this)
                .Forget();
#endif
        }

        [ServerRpc(RequireOwnership = false)]
        public void CmdNotifyMovementComplete(int presentationId, NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid)
                return;

            _movementPresentationCoordinator.NotifyComplete(presentationId, caller.ClientId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestUseCard(
            int handCardInstanceId,
            CardUseSelection selection,
            NetworkConnection caller = null)
        {
            _playerCommandService.HandleUseCardAsync(
                    caller,
                    handCardInstanceId,
                    selection,
                    ServerManager.Clients.Count,
                    this)
                .Forget();
        }

        [ObserversRpc]
        public void RpcPlayMovementPresentation(PlayerMovementData data)
        {
            _movementPresentationCoordinator.PlayClientPresentation(data);
        }

        [Server]
        public void ServerRegisterPlayer(NetworkPlayer player)
        {
            _sessionService.RegisterPlayer(player, OnPlayerPositionChanged);
        }

        [Server]
        public void ServerUnregisterPlayer(NetworkPlayer player)
        {
            _sessionService.UnregisterPlayer(player);
        }

        public void SetLastDiceResult(int diceResult)
        {
            _syncLastDiceRolled.Value = diceResult;
        }

        public void BroadcastMovementPresentation(PlayerMovementData data)
        {
            RpcPlayMovementPresentation(data);
        }

        [Server]
        private void ServerRegisterExistingPlayers()
        {
            NetworkPlayer[] players = FindObjectsByType<NetworkPlayer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            foreach (var player in players)
                ServerRegisterPlayer(player);
        }

        private void ConnectExistingPlayersToStateBridge()
        {
            NetworkPlayer[] players = FindObjectsByType<NetworkPlayer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            foreach (var player in players)
                player.SetStateBridge(_stateBridge);
        }

        private void OnCurrentPlayerChanged(int prev, int next, bool asServer)
        {
            if (asServer)
                return;

            _stateBridge.ApplyCurrentTurnPlayer(next);
        }

        private void OnLastDiceRolledChanged(int prev, int next, bool asServer)
        {
            if (asServer)
                return;

            _stateBridge.ApplyLastDiceResult(next);
        }

        private void OnPlayerPositionChanged(int playerId, int prev, int next, bool asServer)
        {
            if (asServer || prev == next)
                return;

            _stateBridge.ApplyPlayerPosition(playerId, next);
        }
    }
}
