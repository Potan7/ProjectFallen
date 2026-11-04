using System;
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
        private readonly SyncVar<RoomSettings> _roomSettings = new(RoomSettings.Default);
        public RoomSettings CurrentRoomSettings => _roomSettings.Value;
        public bool CanEditRoomSettings => _gameLaunchCoordinator != null && NetworkObject != null && IsServerInitialized && IsClientInitialized &&
            _gameLaunchCoordinator.LaunchState == GameLaunchState.Lobby;
        public event Action RoomSettingsChanged;
        public CardCatalogService CardCatalog => _cardCatalogService;
        public string RoomSettingsError { get; private set; }

        private void Awake() => _roomSettings.OnChange += OnRoomSettingsChanged;

        private void OnRoomSettingsChanged(RoomSettings previous, RoomSettings next, bool asServer)
        {
            _networkSession.RoomSettings = next;
            RoomSettingsChanged?.Invoke();
        }

        public bool ApplyRoomSettings(RoomSettings settings)
        {
            // 호스트의 로컬 서버에서만 적용하며 게임 시작 후에는 규칙을 바꿀 수 없습니다.
            RoomSettingsError = null;
            if (!CanEditRoomSettings || !_cardCatalogService.IsValid) return false;
            if (!settings.ValidateCatalog(_cardCatalogService.Cards, out string error))
            {
                RoomSettingsError = error;
                return false;
            }
            settings = settings.Copy();
            _roomSettings.Value = settings;
            _networkSession.RoomSettings = settings.Copy();
            for (int i = 0; i < PlayerInfos.Count; i++)
            {
                LobbyPlayerInfo player = PlayerInfos[i];
                player.IsReady = player.IsBot;
                PlayerInfos[i] = player;
            }
            return true;
        }

        public event Action<bool> ColorChangeCompleted;

        public bool AreAllPlayersReady
        {
            get
            {
                if (PlayerInfos.Count < 2 || PlayerInfos.Count > 4)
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

        // 서버 시작 시, 이미 연결된 클라이언트들을 로비 명단에 추가하고, 연결 상태 이벤트를 구독합니다.
        public override void OnStartServer()
        {
            base.OnStartServer();

            _lobbyScene = gameObject.scene;
            _roomSettings.Value = _networkSession.RoomSettings;
            InstanceFinder.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            
            // 게임에서 돌아온 경우에도 이미 연결된 전원을 새 로비 명단에 복원합니다.
            foreach (NetworkConnection connection in InstanceFinder.ServerManager.Clients.Values)
                ServerAddPlayer(connection);
            // 로비 복귀 시 봇 자리도 복원합니다. 실제 접속자보다 먼저 명단을 덮어쓰지 않습니다.
            foreach (PlayerInfo player in _networkSession.PlayerInfos ?? Array.Empty<PlayerInfo>())
                if (player.IsBot && PlayerInfos.Count < 4)
                    PlayerInfos.Add(new LobbyPlayerInfo(player.PlayerId, player.PlayerName, player.PlayerColor)
                        { IsBot = true, IsReady = true, IsCardCatalogValid = true });
            // 기존 색 복원 후 구독해 명단 재구성 중 이전 세션 정보를 덮어쓰지 않습니다.
            SubscribePlayerInfos();
            UpdateNetworkSessionPlayerInfos();
        }

        // 클라이언트 시작 시, 연결 상태 이벤트를 구독하고, 로비 명단을 업데이트하며, 카드 카탈로그를 제출합니다.
        public override void OnStartClient()
        {
            base.OnStartClient();
            
            InstanceFinder.ClientManager.OnClientConnectionState += OnClientConnectionState;
            SubscribePlayerInfos();
            UpdateNetworkSessionPlayerInfos();
            SubmitCardCatalogWhenReadyAsync(destroyCancellationToken).Forget();
            _networkSession.RoomSettings = _roomSettings.Value;
        }

        // 카드 카탈로그가 준비될 때까지 기다린 후, 서버에 제출합니다.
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

        // 서버에 플레이어 프로필을 제출하는 명령입니다. 소유권이 필요하지 않으며, 호출자 연결이 유효한지 확인합니다.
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
                if (isValid)
                    TargetReconnectToken(caller, _networkSession.IssueReconnectToken(playerInfo.PlayerId));
                if (!isValid)
                {
                    DevLog.LogWarning(
                        $"[LobbyNetworkManager] Card catalog mismatch for client " +
                        $"{caller.ClientId}. Server={_cardCatalogService.CatalogHash}, " +
                        $"Client={catalogHash}.");
                }

                return;
            }
        }
        
        private void OnDestroy()
        {
            _roomSettings.OnChange -= OnRoomSettingsChanged;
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

        [TargetRpc]
        private void TargetReconnectToken(NetworkConnection target, string token)
        {
            _networkSession.SaveLocalReconnectToken(token);
        }
        
        private void OnPlayerInfosChanged(
            SyncListOperation operation,
            int index,
            LobbyPlayerInfo oldItem,
            LobbyPlayerInfo newItem,
            bool asServer)
        {
            UpdateNetworkSessionPlayerInfos();
        }

        private void SubscribePlayerInfos()
        {
            if (_isPlayerInfosSubscribed)
                return;
            PlayerInfos.OnChange += OnPlayerInfosChanged;
            _isPlayerInfosSubscribed = true;
        }
        
        private void UpdateNetworkSessionPlayerInfos()
        {
            // 씬 전환 중 퇴장 이벤트가 게임 시작 때 확정한 로스터를 덮어쓰지 않게 합니다.
            if (IsServerInitialized && _gameLaunchCoordinator.LaunchState != GameLaunchState.Lobby)
                return;
            _networkSession.SetLobbyPlayerInfos(PlayerInfos);
            _playerControlRegistry.Configure(_networkSession.PlayerInfos);
        }
        
        public bool CanChangePlayerColor(int playerId) => IsClientInitialized &&
            playerId == LocalConnection.ClientId && _gameLaunchCoordinator.LaunchState == GameLaunchState.Lobby;

        public bool CanSelectPlayerColor(int playerId, int colorIndex)
        {
            if (!PlayerColors.IsValidIndex(colorIndex)) return false;
            Color color = PlayerColors.GetColor(colorIndex);
            return !PlayerInfos.Any(player => player.PlayerId != playerId && player.PlayerColor == color);
        }

        public bool ChangePlayerColor(int colorIndex)
        {
            if (!CanChangePlayerColor(LocalConnection.ClientId) || !PlayerColors.IsValidIndex(colorIndex)) return false;
            CmdChangePlayerColor((byte)colorIndex);
            return true;
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdChangePlayerColor(byte colorIndex, NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid || !caller.IsActive) return;
            TargetColorChangeCompleted(caller, TrySetPlayerColor(caller.ClientId, colorIndex));
        }

        private bool TrySetPlayerColor(int playerId, int colorIndex)
        {
            // 발신자 ID는 서버 연결에서만 받고, 허용된 팔레트와 중복 여부를 서버에서 확인합니다.
            if (_gameLaunchCoordinator.LaunchState != GameLaunchState.Lobby || !CanSelectPlayerColor(playerId, colorIndex)) return false;
            for (int i = 0; i < PlayerInfos.Count; i++)
            {
                LobbyPlayerInfo player = PlayerInfos[i];
                if (player.PlayerId != playerId) continue;
                player.PlayerColor = PlayerColors.GetColor(colorIndex);
                PlayerInfos[i] = player;
                return true;
            }
            return false;
        }

        [TargetRpc]
        private void TargetColorChangeCompleted(NetworkConnection connection, bool success) => ColorChangeCompleted?.Invoke(success);

        public void ToggleReady()
        {
            if (IsClientInitialized)
                CmdToggleReady();
        }
        
        public bool CanKickPlayer(int playerId)
        {
            if (CanEditRoomSettings && PlayerInfos.Any(player => player.PlayerId == playerId && player.IsBot))
                return true;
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

        /// <summary>
        /// 서버 명령으로 특정 플레이어를 강퇴합니다. 호출자 연결이 유효한지 확인하고, 로컬 클라이언트는 강퇴할 수 없습니다.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        private void CmdKickPlayer(int playerId, NetworkConnection caller = null)
        {
            if (caller is { IsValid: true, IsLocalClient: true } && CanEditRoomSettings)
            {
                for (int i = 0; i < PlayerInfos.Count; i++)
                    if (PlayerInfos[i].PlayerId == playerId && PlayerInfos[i].IsBot)
                    {
                        PlayerInfos.RemoveAt(i);
                        return;
                    }
            }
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

        /// <summary>
        /// 클라이언트 연결 상태가 변경될 때 호출되는 콜백입니다.
        /// </summary>
        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            DevLog.LogColor($"connection state changed to {args.ConnectionState}.", Color.cyan, this);
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                _gameLaunchCoordinator.RecordConnectionEnd();
                // 클라이언트가 연결을 종료했을 때, 로비 씬에서 나가도록 처리
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != mainMenuScene.Name)
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuScene.Name);
                }
            }
        }

        /// <summary>
        /// 원격 클라이언트 연결 상태가 변경될 때 호출되는 콜백입니다.
        /// </summary>
        /// <param name="conn">연결된 클라이언트의 연결 정보</param>
        /// <param name="args">연결 상태 변경에 대한 정보</param>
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

        /// <summary>
        /// 서버에 플레이어를 추가합니다.
        /// </summary>
        /// <param name="argsConnection">추가할 클라이언트의 연결 정보</param>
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
            
            if (PlayerInfos.Count >= 4)
            {
                argsConnection.Disconnect(true);
                return;
            }
            PlayerInfos.Add(new LobbyPlayerInfo(
                argsConnection.ClientId,
                $"Player {argsConnection.ClientId}",
                GetInitialPlayerColor(argsConnection.ClientId)));
        }

        public bool CanAddBot => CanEditRoomSettings && PlayerInfos.Count < 4 && _cardCatalogService.IsValid;

        public void AddBot()
        {
            if (IsClientInitialized) CmdAddBot();
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdAddBot(NetworkConnection caller = null)
        {
            if (caller is not { IsValid: true, IsActive: true, IsLocalClient: true } || !CanAddBot) return;
            // 양수 PlayerId를 유지하되 실제 접속자 ID와 구분합니다.
            int id = int.MaxValue - 1;
            while (PlayerInfos.Any(player => player.PlayerId == id)) id--;
            PlayerInfos.Add(new LobbyPlayerInfo(id, $"봇 {int.MaxValue - id}", GetInitialPlayerColor(id))
                { IsBot = true, IsReady = true, IsCardCatalogValid = true });
        }

        private Color GetInitialPlayerColor(int clientId)
        {
            // 게임에서 로비로 돌아와도 이미 저장된 색을 유지합니다.
            if (_networkSession.Mode == GameSessionMode.Online && _networkSession.PlayerInfos != null)
            {
                foreach (PlayerInfo player in _networkSession.PlayerInfos)
                {
                    if (player.PlayerId == clientId && PlayerColors.IndexOf(player.PlayerColor) >= 0)
                        return player.PlayerColor;
                }
            }

            for (int i = 0; i < PlayerColors.Count; i++)
            {
                Color color = PlayerColors.GetDefaultColor(i);
                if (!PlayerInfos.Any(player => player.PlayerColor == color))
                    return color;
            }
            return Color.white;
        }

        /// <summary>
        /// 서버에서 플레이어를 제거합니다.
        /// </summary>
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

        /// <summary>
        /// 게임 씬을 로드합니다. 서버에서만 호출 가능하며, 게임 씬 참조가 설정되어 있어야 합니다.
        /// </summary>
        /// <returns></returns>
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

            if (!_networkSession.RoomSettings.ValidateCatalog(_cardCatalogService.Cards, out string settingsError))
            {
                Debug.LogWarning(settingsError);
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

        /// <summary>
        /// 시나리오 테스트용으로 모든 플레이어를 준비 상태로 설정하고 게임 씬을 로드합니다. 개발 빌드에서만 동작합니다.
        /// </summary>
        /// <returns></returns>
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

        /// <summary>
        /// 로컬 핫시트 게임을 시작합니다. 개발 빌드에서만 동작하며, 서버에서만 호출 가능합니다. 플레이어 수는 2~4명이어야 합니다.
        /// </summary>
        /// <param name="playerCount"></param>
        /// <returns></returns>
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

        /// <summary>
        /// 로비를 종료하고 서버 또는 클라이언트 연결을 종료합니다. 서버인 경우 모든 클라이언트를 강제 종료하고 서버를 중지하며, 클라이언트인 경우 서버와의 연결을 종료합니다.
        /// </summary>
        public void ExitLobby()
        {
            _gameLaunchCoordinator.PrepareToLeaveRoom();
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
