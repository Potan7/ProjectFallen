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
using Runtime.Game.UI.GamePlay;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager : NetworkBehaviour, INetworkGameManager, INetworkGameStateBroadcaster, INetworkMovementBroadcaster
    {
        private readonly SyncVar<int> _syncCurrentPlayerId = new(-1);
        private readonly SyncVar<int> _syncLastDiceRolled = new(0);

        private IGameFlowService _gameFlowService;
        private MovementPresentationCoordinator _movementPresentationCoordinator;
        private NetworkGameStateBridge _stateBridge;
        private LocalPlayerContext _localPlayerContext;
        private ServerGameSessionService _sessionService;
        private ServerPlayerCommandService _playerCommandService;
        private NetworkPlayerRegistry _playerRegistry;

        private IDisposable _currentPlayerIdDisposable;

        public NetworkGameStateBridge StateBridge => _stateBridge;

        [Inject]
        public void Construct(
            IGameFlowService gameFlowService,
            MovementPresentationCoordinator movementPresentationCoordinator,
            NetworkGameStateBridge stateBridge,
            LocalPlayerContext localPlayerContext,
            ServerGameSessionService sessionService,
            ServerPlayerCommandService playerCommandService,
            NetworkPlayerRegistry playerRegistry)
        {
            _gameFlowService = gameFlowService;
            _movementPresentationCoordinator = movementPresentationCoordinator;
            _stateBridge = stateBridge;
            _localPlayerContext = localPlayerContext;
            _sessionService = sessionService;
            _playerCommandService = playerCommandService;
            _playerRegistry = playerRegistry;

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

        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            _localPlayerContext.Initialize(ClientManager.Connection.ClientId);
            UnityEngine.Debug.Log($"[NetworkGameManager] OnStartClient called. NetworkObject ObjectId: {ObjectId}, IsClientInitialized: {IsClientInitialized}");
        }

        public override void OnStopServer()
        {
            _currentPlayerIdDisposable?.Dispose();
            _currentPlayerIdDisposable = null;

            base.OnStopServer();
        }

        public void RequestRollDiceFromLocalPlayer()
        {
            int localPlayerId = _localPlayerContext.CurrentPlayerId;

            UnityEngine.Debug.Log($"[NetworkGameManager] RequestRollDiceFromLocalPlayer called. Auto-detected PlayerId: {localPlayerId}, IsClientInitialized: {IsClientInitialized}, IsServerInitialized: {IsServerInitialized}");

            if (!IsClientInitialized)
            {
                UnityEngine.Debug.LogError("[NetworkGameManager] Cannot call ServerRpc: Client is not initialized on this object. Make sure you clicked Start Client / Start Host.");
                return;
            }

            if (localPlayerId < 0)
                return;

            CmdRequestRollDice(localPlayerId);
        }

        public void RequestUseCardFromLocalPlayer(int cardInstanceId, CardUseSelection selection)
        {
            if (!IsClientInitialized)
                return;

            int localPlayerId = _localPlayerContext.CurrentPlayerId;
            if (localPlayerId < 0)
                return;

            CmdRequestUseCard(localPlayerId, cardInstanceId, selection);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdRequestRollDice(
            int playerId,
            NetworkConnection caller = null)
        {
            _playerCommandService
                .HandleRollDiceAsync(
                    caller,
                    playerId,
                    ServerManager.Clients.Count,
                    this,
                    this)
                .Forget();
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
            int playerId,
            int handCardInstanceId,
            CardUseSelection selection,
            NetworkConnection caller = null)
        {
            _playerCommandService.HandleUseCardAsync(
                    caller,
                    playerId,
                    handCardInstanceId,
                    selection,
                    ServerManager.Clients.Count,
                    this,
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
            _sessionService.RegisterPlayer(player);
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

        [Server]
        public void BroadcastVictory(int winnerPlayerId)
        {
            RpcShowVictory(winnerPlayerId);
        }

        [Server]
        public void BroadcastTrapPlacement(ArmedTrapInstance trap)
        {
            if (trap == null || trap.Binding.Kind != TrapBindingKind.BoardTile)
                return;

            int linePlayerId = trap.Binding.PlayerId;
            int tileIndex = trap.Binding.TileIndex;

            // 서버가 가시성을 판정해 비공개 함정의 위치가 다른 클라이언트로 나가지 않게 한다.
            if (trap.Definition.visibility == TrapVisibility.Public)
            {
                RpcSetVisibleTrapIndicator(linePlayerId, tileIndex, visible: true);
                return;
            }

            if (TryGetTrapOwnerConnection(trap, out NetworkConnection owner))
                TargetRpcSetSecretTrapIndicator(owner, linePlayerId, tileIndex, visible: true);
        }

        [Server]
        public void BroadcastTrapRemoval(ArmedTrapInstance trap)
        {
            if (trap == null || trap.Binding.Kind != TrapBindingKind.BoardTile)
                return;

            int linePlayerId = trap.Binding.PlayerId;
            int tileIndex = trap.Binding.TileIndex;

            if (trap.Definition.visibility == TrapVisibility.Public)
            {
                RpcSetVisibleTrapIndicator(linePlayerId, tileIndex, visible: false);
                return;
            }

            if (TryGetTrapOwnerConnection(trap, out NetworkConnection owner))
                TargetRpcSetSecretTrapIndicator(owner, linePlayerId, tileIndex, visible: false);
        }

        public void BroadcastMovementPresentation(PlayerMovementData data)
        {
            RpcPlayMovementPresentation(data);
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

        [ObserversRpc]
        public void RpcShowVictory(int winnerPlayerId)
        {
            _stateBridge.ApplyWinner(winnerPlayerId);
        }

        [ObserversRpc]
        public void RpcSetVisibleTrapIndicator(int linePlayerId, int tileIndex, bool visible)
        {
            _stateBridge.ApplyTrapIndicator(linePlayerId, tileIndex, visible, isSecret: false);
        }

        [TargetRpc]
        public void TargetRpcSetSecretTrapIndicator(
            NetworkConnection target,
            int linePlayerId,
            int tileIndex,
            bool visible)
        {
            _stateBridge.ApplyTrapIndicator(linePlayerId, tileIndex, visible, isSecret: true);
        }

        private bool TryGetTrapOwnerConnection(
            ArmedTrapInstance trap,
            out NetworkConnection owner)
        {
            owner = null;
            if (!_playerRegistry.TryGet(trap.OwnerPlayerId, out NetworkPlayer player) ||
                !player.Owner.IsValid)
            {
                return false;
            }

            owner = player.Owner;
            return true;
        }

    }
}
