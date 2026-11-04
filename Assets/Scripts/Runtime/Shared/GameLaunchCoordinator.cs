using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using FishNet;
using FishNet.Connection;
using FishNet.Managing.Scened;
using FishNet.Object;
using FishNet.Transporting;
using Potan.CoreUtils;
using UnityEngine.SceneManagement;

namespace Runtime.Shared
{
    public enum GameLaunchState
    {
        Lobby,
        LoadingScene,
        WaitingForClients,
        SpawningPlayers,
        WaitingForRegistry,
        Running,
        Failed
    }
    
    public class GameLaunchCoordinator
    {
        private NetworkSession _networkSession;
        private PlayerControlRegistry _playerControlRegistry;
        private bool _isEventSubscribed = false;
        
        private string _targetSceneName;
        private string _lobbySceneName;
        private Scene _gameScene;
        private int _hostClientId = -1;
        
        public GameLaunchState LaunchState { get; private set; } = GameLaunchState.Lobby;
        public Scene GameScene => _gameScene;
        public event System.Action<int> ClientDisconnected;

        public void PrepareToLeaveRoom() => _networkSession.PrepareToLeaveRoom();

        public void RecordConnectionEnd() => _networkSession.RecordConnectionEnd(
            "호스트와 연결이 끊어졌습니다.\n호스트가 실행 중이라면 같은 주소로 다시 참가해 주세요.");
        
        public GameLaunchCoordinator(
            NetworkSession networkSession,
            PlayerControlRegistry playerControlRegistry)
        {
            _networkSession = networkSession;
            _playerControlRegistry = playerControlRegistry;
        }
        
        public bool TryBeginLaunch(IReadOnlyList<LobbyPlayerInfo> lobbyPlayers, string sceneName)
        {
            // 서버에서 게임 시작을 시도할 때만 허용
            if (!InstanceFinder.IsServerStarted)
            {
                DevLog.LogError("[GameLaunchCoordinator] Cannot begin game launch: not running as server.");
                return false;
            }
            
            // 플레이어가 없는 상태에서 게임 시작을 시도하면 실패
            if (lobbyPlayers == null || lobbyPlayers.Count < 2 || lobbyPlayers.Count > 4)
            {
                DevLog.LogError("[GameLaunchCoordinator] Cannot begin game launch: no players in lobby.");
                return false;
            }
            
            if (LaunchState != GameLaunchState.Lobby)
            {
                DevLog.LogWarning("[GameLaunchCoordinator] Launch is already in progress.");
                return false;
            }
            
            // 확정 로스터의 각 온라인 참가자는 실제 활성 Connection과 1:1로 대응해야 한다.
            var clients = InstanceFinder.ServerManager.Clients;
            if (clients.Count != lobbyPlayers.Count(player => !player.IsBot))
            {
                DevLog.LogError(
                    "[GameLaunchCoordinator] Active client count does not match the lobby roster.");
                return false;
            }

            for (int i = 0; i < lobbyPlayers.Count; i++)
            {
                if (lobbyPlayers[i].IsBot) continue;
                if (!clients.TryGetValue(
                        lobbyPlayers[i].PlayerId,
                        out NetworkConnection connection) ||
                    !connection.IsValid ||
                    !connection.IsActive)
                {
                    DevLog.LogError(
                        $"[GameLaunchCoordinator] Lobby player {lobbyPlayers[i].PlayerId} has no active Connection.");
                    return false;
                }
            }
            
            // 전원 준비가 되었는가
            for (int i = 0; i < lobbyPlayers.Count; i++)
            {
                if (!lobbyPlayers[i].IsReady)
                {
                    DevLog.LogError($"[GameLaunchCoordinator] Cannot begin game launch: player {lobbyPlayers[i].PlayerId} is not ready.");
                    return false;
                }

                if (!lobbyPlayers[i].IsCardCatalogValid)
                {
                    DevLog.LogError(
                        $"[GameLaunchCoordinator] Cannot begin game launch: player " +
                        $"{lobbyPlayers[i].PlayerId} has an invalid card catalog.");
                    return false;
                }
            }

            PlayerInfo[] playerInfos = new PlayerInfo[lobbyPlayers.Count];
            for (int i = 0; i < lobbyPlayers.Count; i++)
            {
                playerInfos[i] = new PlayerInfo(lobbyPlayers[i], i);
            }
            _networkSession.SetPlayerInfos(playerInfos);
            _playerControlRegistry.Configure(playerInfos);

            BeginConfiguredLaunch(sceneName);
            return true;
        }

        public bool TryBeginLocalHotseat(
            int controllerClientId,
            int playerCount,
            string sceneName)
        {
            if (!InstanceFinder.IsServerStarted ||
                LaunchState != GameLaunchState.Lobby)
            {
                return false;
            }

            if (playerCount is < 2 or > 4)
            {
                DevLog.LogError(
                    $"[GameLaunchCoordinator] Local hotseat player count must be 2-4: {playerCount}.");
                return false;
            }

            var clients = InstanceFinder.ServerManager.Clients;
            if (clients.Count != 1 ||
                !clients.TryGetValue(controllerClientId, out NetworkConnection connection) ||
                !connection.IsValid ||
                !connection.IsActive)
            {
                DevLog.LogError(
                    "[GameLaunchCoordinator] Local hotseat requires one active host Connection.");
                return false;
            }

            _networkSession.SetLocalHotseatPlayerInfos(
                controllerClientId,
                playerCount);
            _playerControlRegistry.Configure(_networkSession.PlayerInfos);

            BeginConfiguredLaunch(sceneName);
            return true;
        }

        private void BeginConfiguredLaunch(string sceneName)
        {
            _networkSession.CaptureLaunchConnections(InstanceFinder.ServerManager.Clients.Values);
            foreach (var connection in InstanceFinder.ServerManager.Clients.Values)
                if (connection.IsLocalClient) _hostClientId = connection.ClientId;
            if (!_isEventSubscribed)
            {
                InstanceFinder.SceneManager.OnLoadEnd += OnSceneLoadEnd;
                InstanceFinder.SceneManager.OnClientPresenceChangeEnd += OnClientPresenceChanged;
                InstanceFinder.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
                InstanceFinder.ServerManager.OnServerConnectionState += OnServerConnectionState;
                _isEventSubscribed = true;
            }

            // 연결을 유지한 채 게임 종료 후 돌아올 현재 로비 씬을 기억합니다.
            _lobbySceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            _targetSceneName = sceneName;
            LaunchState = GameLaunchState.LoadingScene;
            var loadData = new SceneLoadData(_targetSceneName)
            {
                ReplaceScenes = ReplaceOption.All
            };
            
            InstanceFinder.SceneManager.LoadGlobalScenes(loadData);
        }

        public bool TryReturnToLobby()
        {
            if (!InstanceFinder.IsServerStarted ||
                (LaunchState != GameLaunchState.Running && !_networkSession.IsWaitingForReconnect) ||
                string.IsNullOrWhiteSpace(_lobbySceneName))
            {
                return false;
            }

            // 먼저 상태를 바꿔 중복 버튼 요청이 씬 로드를 다시 시작하지 못하게 합니다.
            LaunchState = GameLaunchState.Lobby;
            _networkSession.ResetReconnectState();
            _targetSceneName = null;
            _gameScene = default;

            var loadData = new SceneLoadData(_lobbySceneName)
            {
                ReplaceScenes = ReplaceOption.All
            };
            InstanceFinder.SceneManager.LoadGlobalScenes(loadData);
            return true;
        }

        private void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped && args.ConnectionId == _hostClientId)
            {
                StopDisconnectedHostAsync().Forget();
                return;
            }
            if (args.ConnectionState != RemoteConnectionState.Stopped ||
                LaunchState == GameLaunchState.Lobby ||
                LaunchState == GameLaunchState.Failed ||
                !_networkSession.IsExpectedClient(args.ConnectionId))
                return;

            // 서버는 살아 있으므로 로스터와 게임 상태를 유지한 채 복귀를 기다립니다.
            _networkSession.MarkDisconnected(args.ConnectionId);
            ClientDisconnected?.Invoke(args.ConnectionId);
        }

        private async UniTask StopDisconnectedHostAsync()
        {
            await UniTask.Yield();
            if (InstanceFinder.IsServerStarted) InstanceFinder.ServerManager.StopConnection(true);
        }

        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState != LocalConnectionState.Stopped)
                return;

            InstanceFinder.SceneManager.OnLoadEnd -= OnSceneLoadEnd;
            InstanceFinder.SceneManager.OnClientPresenceChangeEnd -= OnClientPresenceChanged;
            InstanceFinder.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            InstanceFinder.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            _isEventSubscribed = false;
            _networkSession.ResetReconnectState();
            LaunchState = GameLaunchState.Lobby;
            _targetSceneName = null;
            _gameScene = default;
            _hostClientId = -1;
        }

        private void OnClientPresenceChanged(ClientPresenceChangeEventArgs args)
        {
            // 클라이언트 대기중에만 체크
            if (LaunchState != GameLaunchState.WaitingForClients)
                return;

            // 게임 씬이 아닌 경우 무시
            if (!args.Added || args.Scene != _gameScene)
                return;

            int clientId = args.Connection.ClientId;

            if (!_networkSession.IsExpectedClient(clientId))
                return;

            // 실제 준비 완료는 재접속 인증과 보드 복원을 마친 CmdSessionReady에서 기록합니다.
            TryAdvanceLaunch();
        }

        private void TryAdvanceLaunch()
        {
            if (_networkSession.IsWaitingForReconnect) return;
            // 단계가 올바르고 모든 플레이어가 게임 씬에 들어왔는지 확인
            if (LaunchState != GameLaunchState.WaitingForClients)
                return;
            if (!_networkSession.AreAllClientsLoaded())
                return;

            // 모든 플레이어가 게임 씬에 들어왔으므로 다음 단계로 진행
            LaunchState = GameLaunchState.SpawningPlayers;
            DevLog.Log("[GameLaunchCoordinator] All players entered GameScene.");
        }

        public void NotifyReconnectReady(int clientId)
        {
            _networkSession.MarkClientLoaded(clientId);
            TryAdvanceLaunch();
        }

        public bool TryCompletePlayerSpawning()
        {
            if (LaunchState != GameLaunchState.SpawningPlayers)
                return false;

            LaunchState = GameLaunchState.WaitingForRegistry;
            DevLog.Log("[GameLaunchCoordinator] All NetworkPlayers spawned. Waiting for registry.");
            return true;
        }

        public bool TryCompleteRegistry()
        {
            if (_networkSession.IsWaitingForReconnect) return false;
            if (LaunchState != GameLaunchState.WaitingForRegistry)
                return false;

            LaunchState = GameLaunchState.Running;
            DevLog.Log("[GameLaunchCoordinator] Frozen roster registered. Game is running.");
            return true;
        }

        public void FailLaunch(string reason)
        {
            LaunchState = GameLaunchState.Failed;
            DevLog.LogError(reason);
        }

        private void OnSceneLoadEnd(SceneLoadEndEventArgs args)
        {
            // 서버가 아니면 무시
            if (!args.QueueData.AsServer) return;

            // 로딩 중에 들어와야 체크
            if (LaunchState != GameLaunchState.LoadingScene) return;

            // 게임 씬이 로드되었는지 확인
            foreach (var loadedScene in args.LoadedScenes)
            {
                if (loadedScene.name != _targetSceneName) continue;

                _gameScene = loadedScene;
                LaunchState = GameLaunchState.WaitingForClients;
                TryAdvanceLaunch();
                
                DevLog.Log($"[GameLaunchCoordinator] Scene {_targetSceneName} loaded. Waiting for clients to be present in the scene.");

                return;
            }


        }
    }
}
