using System;
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using R3;
using Runtime.Card;
using Runtime.GameFlow;
using Runtime.Presentation;
using Runtime.Serialization;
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
        private NetworkPlayerRegistry _playerRegistry;
        private DiceTurnService _diceTurnService;
        private MovementPresentationCoordinator _movementPresentationCoordinator;
        private TurnFlowService _turnFlowService;
        private NetworkGameStateBridge _stateBridge;
        private CardFlowService _cardFlowService;

        public NetworkGameStateBridge StateBridge => _stateBridge;

        private bool _gameStarted;
        
        private IDisposable _currentPlayerIdDisposable;

        [Inject]
        public void Construct(
            IGameFlowService gameFlowService,
            NetworkPlayerRegistry playerRegistry,
            DiceTurnService diceTurnService,
            MovementPresentationCoordinator movementPresentationCoordinator,
            TurnFlowService turnFlowService,
            NetworkGameStateBridge stateBridge,
            CardFlowService cardFlowService)
        {
            _gameFlowService = gameFlowService;
            _playerRegistry = playerRegistry;
            _diceTurnService = diceTurnService;
            _movementPresentationCoordinator = movementPresentationCoordinator;
            _turnFlowService = turnFlowService;
            _stateBridge = stateBridge;
            _cardFlowService = cardFlowService;
            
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
            player.SetStateBridge(_stateBridge);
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

            foreach (var player in players)
                ServerRegisterPlayer(player);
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

        public void SetLastDiceResult(int diceResult)
        {
            _syncLastDiceRolled.Value = diceResult;
        }

        public void BroadcastMovementPresentation(PlayerMovementData data)
        {
            RpcPlayMovementPresentation(data);
        }

        private void ConnectExistingPlayersToStateBridge()
        {
            NetworkPlayer[] players = FindObjectsByType<NetworkPlayer>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            foreach (var player in players)
                player.SetStateBridge(_stateBridge);
        }

        public void RequestUseCardFromLocalPlayer(int cardInstanceId)
        {

            if (!IsClientInitialized)
                return;

            CmdRequestUseCard(cardInstanceId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestUseCard(int handCardInstanceId, NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid)
                return;

            int playerId = caller.ClientId;
            if (_syncCurrentPlayerId.Value != playerId) return;
            if (!_playerRegistry.TryGet(playerId, out var player)) return;
            
            HandleUseCardAsync(player, handCardInstanceId).Forget();

            // 1. 현재 턴인지 검증
            // 2. playerId의 NetworkPlayer 찾기
            // 3. player.ServerTryRemoveCardByInstanceId(handCardInstanceId, out int cardId)
            // 4. CardDatabase.GetCardData(cardId)
            // 5. CardEffectResolver 실행
        }

        private async UniTaskVoid HandleUseCardAsync(NetworkPlayer player, int handCardInstanceId)
        {
            bool used = await _cardFlowService.ServerTryUseCardAsync(player, handCardInstanceId);
            if (!used)
                Debug.LogWarning($"[NetworkGameManager] Failed to use card. PlayerId: {player.PlayerId}, HandCardInstanceId: {handCardInstanceId}", this);
        }
    }
}
