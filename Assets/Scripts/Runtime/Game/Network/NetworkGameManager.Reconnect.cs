using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using R3;
using Runtime.Game.Card;
using Runtime.Game.Board;
using Runtime.Game.GameFlow;
using Runtime.Game.UI.GamePlay;
using Runtime.Shared;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager
    {
        private readonly SyncVar<string> _syncReconnectNames = new("");
        private NetworkSession _networkSession;
        private PlayerControlRegistry _controls;
        private CardCatalogService _catalog;
        private CardResponseCoordinator _responses;
        private CardFlowService _cardFlow;
        private ITrapRegistry _traps;
        private GameMenuView _reconnectView;
        private bool _clientSessionReady;
        private BoardGeneratorView _reconnectBoard;
        private readonly HashSet<int> _authenticatedSessionClients = new();
        private readonly HashSet<int> _readySessionClients = new();
        private GameSessionSettings _reconnectSettings;

        [Inject]
        public void ConstructReconnect(NetworkSession session, PlayerControlRegistry controls,
            CardCatalogService catalog, CardResponseCoordinator responses, CardFlowService cardFlow,
            ITrapRegistry traps, GameMenuView menuView, BoardGeneratorView board, GameSessionSettings settings,
            ICardDatabase database)
        {
            _networkSession = session;
            _controls = controls;
            _catalog = catalog;
            _responses = responses;
            _cardFlow = cardFlow;
            _traps = traps;
            _reconnectView = menuView;
            _reconnectBoard = board;
            _reconnectSettings = settings;
            _reconnectCardDatabase = database;
            _syncReconnectNames.OnChange += OnReconnectNamesChanged;
            menuView.OnCancelReconnectClicked.Subscribe(_ => CmdCancelReconnectWait())
                .AddTo(destroyCancellationToken);
        }

        private void StartReconnectServer()
        {
            _gameLaunchCoordinator.ClientDisconnected += SuspendDisconnectedClient;
            _networkSession.ReconnectStateChanged += RefreshReconnectWaiting;
            RefreshReconnectWaiting();
        }

        private void StopReconnectServer()
        {
            _gameLaunchCoordinator.ClientDisconnected -= SuspendDisconnectedClient;
            _networkSession.ReconnectStateChanged -= RefreshReconnectWaiting;
        }

        private void SuspendDisconnectedClient(int clientId)
        {
            _authenticatedSessionClients.Remove(clientId);
            _readySessionClients.Remove(clientId);
            foreach (int id in _playerRegistry.GetSortedPlayerIds())
                if (_playerRegistry.TryGet(id, out NetworkPlayer player) && player.Owner.ClientId == clientId)
                    // 연결 정리 전에 소유권을 분리해 서버의 손패와 카드 상태가 Despawn되지 않게 합니다.
                    player.NetworkObject.RemoveOwnership();
            RefreshReconnectWaiting();
        }

        private void RefreshReconnectWaiting()
        {
            if (IsServerInitialized) _syncReconnectNames.Value = _networkSession.GetReconnectWaitingNames();
        }

        private void OnReconnectNamesChanged(string previous, string next, bool asServer)
        {
            if (!IsClientInitialized) return;
            if (!IsServerInitialized) _networkSession.SetWaitingForReconnect(!string.IsNullOrEmpty(next));
            _reconnectView.SetReconnectWaiting(next, IsLocalHost);
        }

        private async UniTask JoinGameSessionAsync()
        {
            await UniTask.WaitUntil(() => _catalog.IsReady, cancellationToken: destroyCancellationToken);
            if (IsClientInitialized)
                CmdJoinGameSession(_networkSession.LocalReconnectToken, _catalog.CatalogHash);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdJoinGameSession(string token, CardCatalogHash catalogHash, NetworkConnection caller = null)
        {
            if (caller is not { IsValid: true, IsActive: true }) return;
            bool hotseat = caller.IsLocalClient && _networkSession.Mode == GameSessionMode.LocalHotseat;
            int playerId = -1, oldClientId = caller.ClientId;
            // 첫 입장은 서버가 로비에서 확정한 Connection 자체로 확인하고, 새 연결만 키로 인증합니다.
            bool initialConnection = _networkSession.TryAuthorizeLaunchConnection(caller, out playerId);
            if (!_catalog.IsValid || !_catalog.CatalogHash.Equals(catalogHash) ||
                (!hotseat && !initialConnection && !_networkSession.TryBindReconnect(token, caller.ClientId, out playerId, out oldClientId)))
            {
                Debug.LogWarning($"[NetworkGameManager] Session entry rejected: client {caller.ClientId}, initial connection {initialConnection}, catalog match {_catalog.IsValid && _catalog.CatalogHash.Equals(catalogHash)}.");
                caller.Disconnect(true);
                return;
            }

            _controls.Configure(_networkSession.PlayerInfos);
            _authenticatedSessionClients.Add(caller.ClientId);
            foreach (int id in _controls.GetControlledPlayerIds(caller.ClientId))
                if (_playerRegistry.TryGet(id, out NetworkPlayer player)) player.NetworkObject.GiveOwnership(caller);
            _responses.RebindClient(oldClientId, caller.ClientId);
            _movementPresentationCoordinator.RebindClient(oldClientId, caller.ClientId);
            TargetRestoreSession(caller, _networkSession.PlayerInfos, _networkSession.Mode, _syncBoardSeed.Value,
                _syncCurrentPlayerId.Value, _syncLastDiceRolled.Value, _cardFlow.IsActionCardLimitReached,
                hotseat ? "" : _networkSession.IssueReconnectToken(playerId), _networkSession.RoomSettings);
            RpcUpdateSessionRoster(_networkSession.PlayerInfos);
        }

        [TargetRpc]
        private void TargetRestoreSession(NetworkConnection target, PlayerInfo[] players, GameSessionMode mode,
            int seed, int currentPlayerId, int dice, bool actionLimitReached, string reconnectToken, RoomSettings roomSettings)
        {
            if (!string.IsNullOrEmpty(reconnectToken)) _networkSession.SaveLocalReconnectToken(reconnectToken);
            if (!IsServerInitialized) _networkSession.SetPlayerInfos(players, mode);
            _controls.Configure(players);
            _localPlayerContext.Initialize(ClientManager.Connection.ClientId);
            _clientSessionReady = true;
            // 일반 참가와 재접속 모두 서버의 맵 규칙을 받은 뒤 보드를 생성합니다.
            if (!IsServerInitialized) _networkSession.RoomSettings = roomSettings.Copy();
            _boardService.Initialize(seed);
            _stateBridge.ApplyCurrentTurnPlayer(currentPlayerId);
            _stateBridge.ApplyLastDiceResult(dice);
            _stateBridge.ApplyActionCardLimitReached(actionLimitReached);
            _stateBridge.ApplyPersistentEffects(_syncPersistentEffects.Value);
            _reconnectView.SetReconnectWaiting(_syncReconnectNames.Value, IsLocalHost);
            NotifySessionReadyAsync().Forget();
        }

        private async UniTask NotifySessionReadyAsync()
        {
            // 보드와 UI의 Start가 끝난 뒤 선택 창과 비공개 손패를 다시 전달받습니다.
            await UniTask.WaitUntil(() => _reconnectBoard.IsReady, cancellationToken: destroyCancellationToken);
            CmdSessionReady();
        }

        [ObserversRpc]
        private void RpcUpdateSessionRoster(PlayerInfo[] players)
        {
            if (IsServerInitialized || !_clientSessionReady) return;
            _networkSession.SetPlayerInfos(players, _networkSession.Mode);
            _controls.Configure(players);
            _localPlayerContext.Initialize(ClientManager.Connection.ClientId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdSessionReady(NetworkConnection caller = null)
        {
            if (caller is not { IsValid: true, IsActive: true } || !_authenticatedSessionClients.Contains(caller.ClientId)) return;
            IReadOnlyList<int> ids = _controls.GetControlledPlayerIds(caller.ClientId);
            if (ids.Count == 0) return;
            if (!_readySessionClients.Add(caller.ClientId)) return;
            foreach (int id in ids)
            {
                if (_playerRegistry.TryGet(id, out NetworkPlayer player)) player.ServerSyncHand();
                _draftService.ResendPending(id);
                _phase4CardState.ResendPending(id);
                RestoreTraps(caller, id);
                _networkSession.CompleteReconnect(id);
            }
            _gameLaunchCoordinator.NotifyReconnectReady(caller.ClientId);
            _sessionService.TryStartGame();
            ResendPendingResponse();
            TargetRestorePositions(caller);
            TargetRestoreStatistics(caller, _gameFlowService.WinnerPlayerId,
                _statistics.CreateSnapshot(_playerRegistry.GetSortedPlayerIds()));
        }

        [TargetRpc]
        private void TargetRestoreStatistics(NetworkConnection target, int winner, PlayerStatisticsData[] statistics)
        {
            if (winner >= 0) _stateBridge.ApplyVictory(winner, statistics);
            else foreach (var data in statistics) _stateBridge.ApplyPlayerStatistics(data);
        }

        [TargetRpc]
        private void TargetRestorePositions(NetworkConnection target)
        {
            foreach (NetworkPlayer player in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                _stateBridge.ApplyPlayerPosition(player.PlayerId, player.CurrentPosition.Value);
        }

        private void RestoreTraps(NetworkConnection target, int playerId)
        {
            var traps = new List<ArmedTrapInstance>();
            _traps.CollectAll(traps);
            foreach (ArmedTrapInstance trap in traps)
            {
                bool owner = trap.OwnerPlayerId == playerId;
                if (!owner && trap.Definition.visibility != TrapVisibility.Public) continue;
                TargetUpsertTrapCard(target, trap.InstanceId, trap.OwnerPlayerId,
                    trap.Binding.Kind == TrapBindingKind.BoardTile, trap.Binding.PlayerId, trap.Binding.TileIndex,
                    owner ? trap.SourceCard.namespaceId : "");
            }
        }

        private void ResendPendingResponse()
        {
            var root = _responses.GetRootEntry();
            var current = _responses.GetCurrentEntry();
            if (root == null || current == null) return;
            if (!_catalog.IsReady) return;
            // 기존 브로드캐스트가 수신자별 숨김 여부를 판단하므로 비공개 카드 정보가 새지 않습니다.
            _reconnectCardDatabase.TryGetNetworkCardId(current.Card.namespaceId, out ulong cardId);
            _reconnectCardDatabase.TryGetNetworkCardId(root.Card.namespaceId, out ulong rootId);
            var resolution = _responses.ResolveResponseStack();
            BroadcastCardUseStarted(_responses.PendingCardPlayId, current.EntryId, current.PlayerId, cardId,
                current.Card.concealUseAnnouncement && !current.IsTrapTrigger, _responses.WaitsForCounter,
                current.Selection, root.EntryId, root.PlayerId, rootId,
                root.Card.concealUseAnnouncement && !root.IsTrapTrigger,
                resolution.GetSelection(root.EntryId), root.IsTrapTrigger, _responses.RemainingSeconds);
        }

        private ICardDatabase _reconnectCardDatabase;

        [ServerRpc(RequireOwnership = false)]
        private void CmdCancelReconnectWait(NetworkConnection caller = null)
        {
            if (caller is { IsLocalClient: true } && _networkSession.IsWaitingForReconnect &&
                _gameLaunchCoordinator.TryReturnToLobby())
                _reconnectSettings.CancelSession();
        }

        private bool CanAcceptGameInput(NetworkConnection caller) =>
            caller is { IsValid: true, IsActive: true } &&
            _authenticatedSessionClients.Contains(caller.ClientId) && !_networkSession.IsWaitingForReconnect;
    }
}
