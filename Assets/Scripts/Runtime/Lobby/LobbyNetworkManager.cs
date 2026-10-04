using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Text;
using Eflatun.SceneReference;
using FishNet;
using FishNet.Connection;
using FishNet.Managing.Scened;
using FishNet.Object;
using Cysharp.Threading.Tasks;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using Potan.CoreUtils;
using Runtime.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using VContainer;

namespace Runtime.Lobby
{
    public class LobbyNetworkManager : NetworkBehaviour
    {
        [Header("Lobby Settings")] [SerializeField]
        private SceneReference gameScene;
        [SerializeField] private SceneReference mainMenuScene;

        public readonly SyncList<LobbyPlayerInfo> PlayerInfos = new SyncList<LobbyPlayerInfo>();

        public bool AreAllPlayersReady
        {
            get
            {
                if (PlayerInfos.Count == 0)
                    return false;

                for (int i = 0; i < PlayerInfos.Count; i++)
                {
                    if (!PlayerInfos[i].IsReady)
                        return false;
                }

                return true;
            }
        }
        
        private Scene _lobbyScene;
        
        private GameLaunchCoordinator _gameLaunchCoordinator;
        private NetworkSession _networkSession;
        private PlayerControlRegistry _playerControlRegistry;
        private CardCatalogService _cardCatalogService;
        private bool _isPlayerInfosSubscribed;
        
        [Inject]
        public void Initialize(
            GameLaunchCoordinator gameLaunchCoordinator,
            NetworkSession networkSession,
            PlayerControlRegistry playerControlRegistry,
            CardCatalogService cardCatalogService)
        {
            _gameLaunchCoordinator = gameLaunchCoordinator;
            _networkSession = networkSession;
            _playerControlRegistry = playerControlRegistry;
            _cardCatalogService = cardCatalogService;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();

            _lobbyScene = gameObject.scene;
            InstanceFinder.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            
            // 게임에서 돌아온 경우에도 이미 연결된 전원을 새 로비 명단에 복원합니다.
            foreach (NetworkConnection connection in InstanceFinder.ServerManager.Clients.Values)
                ServerAddPlayer(connection);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            
            InstanceFinder.ClientManager.OnClientConnectionState += OnClientConnectionState;
            PlayerInfos.OnChange += OnPlayerInfosChanged;
            _isPlayerInfosSubscribed = true;
            UpdateNetworkSessionPlayerInfos();
            SubmitCardCatalogWhenReadyAsync(destroyCancellationToken).Forget();
        }

        private async UniTask SubmitCardCatalogWhenReadyAsync(
            System.Threading.CancellationToken cancellationToken)
        {
            await UniTask.WaitUntil(
                _cardCatalogService,
                static service => service.IsReady,
                cancellationToken: cancellationToken);

            if (!IsClientInitialized || !_cardCatalogService.IsValid)
                return;

            CmdSubmitPlayerProfile(_cardCatalogService.CatalogHash, _networkSession.LocalPlayerName);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdSubmitPlayerProfile(
            CardCatalogHash catalogHash,
            string playerName,
            NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid)
                return;

            bool isValid =
                _cardCatalogService.IsValid &&
                _cardCatalogService.CatalogHash.Equals(catalogHash);
            for (int i = 0; i < PlayerInfos.Count; i++)
            {
                LobbyPlayerInfo playerInfo = PlayerInfos[i];
                if (playerInfo.PlayerId != caller.ClientId)
                    continue;

                string name = NetworkSession.NormalizePlayerName(playerName);
                playerInfo.PlayerName = string.IsNullOrEmpty(name) ? $"Player {caller.ClientId}" : name;
                playerInfo.IsCardCatalogValid = isValid;
                PlayerInfos[i] = playerInfo;
                if (!isValid)
                {
                    Debug.LogWarning(
                        $"[LobbyNetworkManager] Card catalog mismatch for client " +
                        $"{caller.ClientId}. Server={_cardCatalogService.CatalogHash}, " +
                        $"Client={catalogHash}.");
                }

                return;
            }
        }

        private void OnDestroy()
        {
            if (_isPlayerInfosSubscribed)
            {
                PlayerInfos.OnChange -= OnPlayerInfosChanged;
                _isPlayerInfosSubscribed = false;
            }

            if (InstanceFinder.ServerManager != null)
            {
                InstanceFinder.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            }

            if (InstanceFinder.ClientManager != null)
            {
                InstanceFinder.ClientManager.OnClientConnectionState -= OnClientConnectionState;
            }
        }

        private void OnPlayerInfosChanged(
            SyncListOperation operation,
            int index,
            LobbyPlayerInfo oldItem,
            LobbyPlayerInfo newItem,
            bool asServer)
        {
            if (asServer)
                return;

            UpdateNetworkSessionPlayerInfos();
        }

        private void UpdateNetworkSessionPlayerInfos()
        {
            _networkSession.SetLobbyPlayerInfos(PlayerInfos);
            _playerControlRegistry.Configure(_networkSession.PlayerInfos);
        }

        public void ToggleReady()
        {
            if (IsClientInitialized)
                CmdToggleReady();
        }

        public bool CanKickPlayer(int playerId)
        {
            return IsServerInitialized &&
                   InstanceFinder.ServerManager.Clients.TryGetValue(
                       playerId,
                       out NetworkConnection connection) &&
                   !connection.IsLocalClient;
        }

        public void KickPlayer(int playerId)
        {
            if (IsClientInitialized)
                CmdKickPlayer(playerId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdToggleReady(NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid)
                return;

            for (int i = 0; i < PlayerInfos.Count; i++)
            {
                LobbyPlayerInfo playerInfo = PlayerInfos[i];
                if (playerInfo.PlayerId != caller.ClientId)
                    continue;

                playerInfo.IsReady = !playerInfo.IsReady;
                PlayerInfos[i] = playerInfo;
                return;
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdKickPlayer(int playerId, NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid || !caller.IsLocalClient ||
                playerId == caller.ClientId ||
                !InstanceFinder.ServerManager.Clients.TryGetValue(
                    playerId,
                    out NetworkConnection target))
            {
                return;
            }

            target.Disconnect(true);
        }

        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            DevLog.LogColor($"connection state changed to {args.ConnectionState}.", Color.cyan, this);
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                // 클라이언트가 연결을 종료했을 때, 로비 씬에서 나가도록 처리
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != mainMenuScene.Name)
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuScene.Name);
                }
            }
        }

        private void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            int clientId = conn.ClientId;

            // 1. 클라이언트가 서버에 완전히 연결되었을 때 (입장)
            if (args.ConnectionState == RemoteConnectionState.Started)
            {
                DevLog.LogColor($"Client {clientId} connected.", Color.green, this);
                ServerAddPlayer(conn);
            }
            // 2. 클라이언트 연결이 끊겼을 때 (퇴장 - 버튼 클릭, 창 닫기, 튕김 모두 포함)
            else if (args.ConnectionState == RemoteConnectionState.Stopped)
            {
                DevLog.LogColor($"Client {clientId} disconnected.", Color.red, this);
                ServerRemovePlayer(conn);
            }
        }

        [Server]
        private void ServerAddPlayer(NetworkConnection argsConnection)
        {
            foreach (var playerInfo in PlayerInfos)
            {
                if (playerInfo.PlayerId == argsConnection.ClientId)
                {
                    DevLog.LogWarning($"[LobbyNetworkBridge] Player with ID {argsConnection.ClientId} already exists in the lobby.", this);
                    return;
                }
            }
            
            PlayerInfos.Add(new LobbyPlayerInfo(argsConnection.ClientId, $"Player {argsConnection.ClientId}"));
        }

        [Server]
        private void ServerRemovePlayer(NetworkConnection argsConnection)
        {
            int targetId = argsConnection.ClientId;
            for (int i = 0; i < PlayerInfos.Count; i++)
            {
                if (PlayerInfos[i].PlayerId == targetId)
                {
                    PlayerInfos.RemoveAt(i);
                    return;
                }
            }
            DevLog.LogWarning($"Player with ID {targetId} not found in the lobby.", this);
        }

        [Server]
        public bool LoadGameScene()
        {
            if (!IsServerInitialized)
            {
                Debug.LogWarning("[LobbyNetworkBridge] Only the server can initiate scene loading.");
                return false;
            }

            if (gameScene == null)
            {
                Debug.LogError("[LobbyNetworkBridge] Game scene reference is not set.");
                return false;
            }

            return _gameLaunchCoordinator.TryBeginLaunch(
                PlayerInfos,
                gameScene.Name);

            // SceneLoadData loadData = new SceneLoadData(gameScene.Name)
            // {
            //     ReplaceScenes = ReplaceOption.All
            // };
            // InstanceFinder.SceneManager.LoadGlobalScenes(loadData);
        }

        [Server]
        public bool LoadGameSceneForScenario()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            for (int i = 0; i < PlayerInfos.Count; i++)
            {
                LobbyPlayerInfo playerInfo = PlayerInfos[i];
                playerInfo.IsReady = true;
                PlayerInfos[i] = playerInfo;
            }

            return LoadGameScene();
#else
            return false;
#endif
        }

        [Server]
        public bool LoadLocalHotseatGame(int playerCount)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!IsServerInitialized)
            {
                Debug.LogWarning(
                    "[LobbyNetworkManager] Only the server can start local hotseat.");
                return false;
            }

            if (!_cardCatalogService.IsReady || !_cardCatalogService.IsValid)
            {
                Debug.LogError(
                    "[LobbyNetworkManager] Local card catalog is not valid.");
                return false;
            }

            if (gameScene == null)
            {
                Debug.LogError(
                    "[LobbyNetworkManager] Game scene reference is not set.");
                return false;
            }

            if (playerCount is < 2 or > 4)
            {
                Debug.LogError(
                    $"[LobbyNetworkManager] Local hotseat player count must be 2-4: {playerCount}.");
                return false;
            }

            if (InstanceFinder.ServerManager.Clients.Count != 1)
            {
                Debug.LogError(
                    "[LobbyNetworkManager] Local hotseat requires the host to be the only connected client.");
                return false;
            }

            int hostClientId = InstanceFinder.ServerManager.Clients.First().Key;

            // 치트도 정식 로스터 확정 및 씬 전환 순서를 우회하지 않는다.
            return _gameLaunchCoordinator.TryBeginLocalHotseat(
                hostClientId,
                playerCount,
                gameScene.Name);
#else
            return false;
#endif
        }

        public void ExitLobby()
        {
            if (IsServerInitialized)
            {
                // 서버인 경우, 모든 클라이언트를 종료시키고 서버를 종료
                foreach (var pair in InstanceFinder.ServerManager.Clients)
                {
                    pair.Value.Disconnect(true);
                }
                InstanceFinder.ServerManager.StopConnection(true);
            }
            else if (IsClientInitialized)
            {
                // 클라이언트인 경우, 서버와의 연결을 종료
                InstanceFinder.ClientManager.StopConnection();
            }
        }
    }
}
