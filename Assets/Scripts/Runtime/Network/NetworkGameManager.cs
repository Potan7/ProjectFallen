using System;
using Cysharp.Threading.Tasks;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using R3;
using Runtime.GameFlow;
using Runtime.Presentation;
using Runtime.Serialization;
using Runtime.UI.GamePlay;
using UnityEngine;
using VContainer;

namespace Runtime.Network
{
    public sealed class NetworkGameManager : NetworkBehaviour, INetworkGameManager, INetworkGameStateBroadcaster, INetworkMovementBroadcaster
    {
        [SerializeField] private int minimumPlayerCount = 2;

        private readonly SyncVar<int> _syncCurrentPlayerId = new(-1);
        private readonly SyncVar<int> _syncLastDiceRolled = new(0);

        private IGameFlowService _gameFlowService;
        private GameUIState _gameUIState;
        private NetworkPlayerRegistry _playerRegistry;
        private DiceTurnService _diceTurnService;
        private MovementPresentationCoordinator _movementPresentationCoordinator;
        private TurnFlowService _turnFlowService;

        private bool _gameStarted;
        
        private IDisposable _currentPlayerIdDisposable;

        [Inject]
        public void Construct(
            IGameFlowService gameFlowService,
            GameUIState gameUIState,
            NetworkPlayerRegistry playerRegistry,
            DiceTurnService diceTurnService,
            MovementPresentationCoordinator movementPresentationCoordinator,
            TurnFlowService turnFlowService)
        {
            _gameFlowService = gameFlowService;
            _gameUIState = gameUIState;
            _playerRegistry = playerRegistry;
            _diceTurnService = diceTurnService;
            _movementPresentationCoordinator = movementPresentationCoordinator;
            _turnFlowService = turnFlowService;
            
            Debug.Log("[NetworkGameManager] Services injected successfully.", this);
        }

        private void Awake()
        {
            _syncCurrentPlayerId.OnChange += OnCurrentPlayerChanged;
            _syncLastDiceRolled.OnChange += OnLastDiceRolledChanged;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();

            Debug.Log("[NetworkGameManager] OnStartServer called.");
            
            if (IsServerInitialized)
            {
                _currentPlayerIdDisposable?.Dispose();
                _currentPlayerIdDisposable = _gameFlowService.CurrentTurnPlayerId
                    .Where(id => id >= 0)
                    .Subscribe(this, (id, manager) => manager._syncCurrentPlayerId.Value = id);
            }

            ServerRegisterExistingPlayers();
            ServerTryStartGame();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            Debug.Log($"[NetworkGameManager] OnStartClient called. NetworkObject ObjectId: {ObjectId}, IsClientInitialized: {IsClientInitialized}");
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

            Debug.Log($"[NetworkGameManager] RequestRollDiceFromLocalPlayer called. Auto-detected PlayerId: {localPlayerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}");

            if (!IsClientInitialized)
            {
                Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.");
                return;
            }

            CmdRequestRollDice(localPlayerId);
        }

        [ServerRpc(RequireOwnership = false)]
        public void CmdRequestRollDice(int playerId)
        {
            _diceTurnService.HandleRollDiceAsync(playerId, ServerManager.Clients.Count, this, this).Forget();
        }

        [ServerRpc(RequireOwnership = false)]
        public void CmdNotifyMovementComplete(int connectionId)
        {
            _movementPresentationCoordinator.NotifyComplete(connectionId);
        }

        [ObserversRpc]
        public void RpcPlayMovementPresentation(PlayerMovementData data)
        {
            _movementPresentationCoordinator.PlayClientPresentation(data);
        }

        [Server]
        public void ServerRegisterPlayer(NetworkPlayer player)
        {
            _playerRegistry.Register(player, OnPlayerPositionChanged);
            ServerTryStartGame();
        }

        [Server]
        public void ServerUnregisterPlayer(NetworkPlayer player)
        {
            _playerRegistry.Unregister(player);
        }

        [Server]
        private void ServerRegisterExistingPlayers()
        {
            NetworkPlayer[] players = FindObjectsByType<NetworkPlayer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            for (int i = 0; i < players.Length; i++)
                ServerRegisterPlayer(players[i]);
        }

        [Server]
        private void ServerTryStartGame()
        {
            if (_gameStarted)
                return;

            if (_playerRegistry.Count < minimumPlayerCount)
            {
                Debug.Log($"[NetworkGameManager] Waiting for more players. {_playerRegistry.Count}/{minimumPlayerCount}");
                return;
            }

            _gameStarted = true;

            var playerIds = _playerRegistry.GetSortedPlayerIds();
            // _gameFlowService.StartGame(playerIds);
            _turnFlowService.StartGameAsync(playerIds).Forget();
            
            Debug.Log($"[NetworkGameManager] Game started with {playerIds.Count} players.", this);
        }

        private void OnCurrentPlayerChanged(int prev, int next, bool asServer)
        {
            if (asServer || _gameUIState == null)
                return;

            _gameUIState.CurrentTurnPlayerId.Value = next;
        }

        private void OnLastDiceRolledChanged(int prev, int next, bool asServer)
        {
            if (asServer || _gameUIState == null)
                return;

            _gameUIState.LastDiceResult.Value = next;
        }

        private void OnPlayerPositionChanged(int playerId, int prev, int next, bool asServer)
        {
            if (asServer || _gameUIState == null || prev == next)
                return;

            _gameUIState.PlayerPositions[playerId] = next;
        }

        public void SetLastDiceResult(int diceResult)
        {
            _syncLastDiceRolled.Value = diceResult;
        }

        public void BroadcastMovementPresentation(PlayerMovementData data)
        {
            RpcPlayMovementPresentation(data);
        }
    }
}
