using System;
using System.Net;
using System.Threading;
using Cysharp.Threading.Tasks;
using Eflatun.SceneReference;
using FishNet;
using FishNet.Managing.Scened;
using FishNet.Transporting;
using R3;
using Runtime.Shared;
using UnityEngine;
using VContainer;

namespace Runtime.MainMenu
{
    /// <summary>
    /// 메인 메뉴에서 서버/클라이언트 시작을 중재하고, 
    /// 호스트 시작 시 지정된 다음 씬(예: 로비 씬 또는 게임플레이 씬)으로 글로벌 씬 전환을 관리하는 컴포넌트입니다.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        private enum ConnectionAttempt
        {
            None,
            Host,
            Client
        }

        [Header("Scene Routing Configuration")]
        [SerializeField]
        private SceneReference lobbyScene;
        
        [Header("UI References")]
        [SerializeField] private MainMenuUIManager uiManager;

        [Header("Connection Settings")]
        [SerializeField] private float clientConnectTimeoutSeconds = 8f;

        private ConnectionAttempt _connectionAttempt;
        private CancellationTokenSource _connectTimeoutCts;
        private NetworkSession _networkSession;

        [Inject]
        public void Initialize(NetworkSession networkSession)
        {
            _networkSession = networkSession;
        }

        private void Start()
        {
            uiManager.OnHostButtonClicked
                .Subscribe(this, (_, man) => man.ActionStartHost())
                .AddTo(destroyCancellationToken);
            
            uiManager.OnJoinButtonClicked
                .Subscribe(this, (_, man) => man.ActionStartClient())
                .AddTo(destroyCancellationToken);

            uiManager.SetLoadingScreenActive(false);
            _networkSession.SetWaitingForReconnect(false);
            uiManager.SetConnectionButtonsInteractable(true);
            string connectionEndMessage = _networkSession.ConsumeConnectionEndMessage();
            if (!string.IsNullOrEmpty(connectionEndMessage))
                uiManager.ShowErrorMessage(connectionEndMessage);
            
            // 서버 연결 성공(Started) 상태 이벤트를 감지하기 위해 콜백을 이벤트에 구독합니다.
            InstanceFinder.ServerManager.OnServerConnectionState += OnServerConnectionState;
            InstanceFinder.ClientManager.OnClientConnectionState += OnClientConnectionState;
        }

        private void OnDestroy()
        {
            CancelConnectTimeout();

            // 메모리 누수 방지를 위해 수명주기가 끝날 때 이벤트를 안전하게 해제합니다.
            if (InstanceFinder.ServerManager != null)
            {
                InstanceFinder.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            }

            if (InstanceFinder.ClientManager != null)
            {
                InstanceFinder.ClientManager.OnClientConnectionState -= OnClientConnectionState;
            }
        }
        
        public void ActionStartHost()
        {
            if (!TryBeginConnectionAttempt(ConnectionAttempt.Host))
                return;
            _networkSession.ResetReconnectState();

            bool startAccepted = InstanceFinder.ServerManager.StartConnection();
            if (!startAccepted && _connectionAttempt == ConnectionAttempt.Host)
                FailHostStart("서버 시작 요청이 거부되었습니다.\n포트를 사용 중인지 확인해 주세요.");
        }

        public void ActionStartClient()
        {
            ActionStartClient(uiManager.ServerAddress);
        }

        public void ActionStartClient(string serverAddress)
        {
            if (string.IsNullOrWhiteSpace(serverAddress))
                serverAddress = "localhost";

            if (serverAddress != "localhost" && !IPAddress.TryParse(serverAddress, out _))
            {
                Debug.LogError($"[MainMenuManager] Invalid server IP address: {serverAddress}");
                uiManager.ShowErrorMessage($"올바르지 않은 IP 주소 형식입니다.\n입력값: {serverAddress}\n(예: 127.0.0.1 또는 localhost)");
                return;
            }

            if (!TryBeginConnectionAttempt(ConnectionAttempt.Client))
                return;

            StartConnectTimeout();
            
            // 클라이언트 접속 (서버 연결 완료 시 서버가 지정한 글로벌 씬으로 자동 이동함)
            bool startAccepted = InstanceFinder.ClientManager.StartConnection(serverAddress);
            if (!startAccepted && _connectionAttempt == ConnectionAttempt.Client)
                FailClientStart("서버 접속 요청을 시작할 수 없습니다.\n네트워크 상태를 확인해 주세요.");
        }

        /// <summary>
        /// FishNet 서버의 연결 상태 변화를 추적하는 콜백 함수입니다.
        /// </summary>
        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                // [호스트용] 서버가 시작 완료되면 글로벌 씬 동기 전환 개시
                case LocalConnectionState.Started:
                {
                    if (_connectionAttempt != ConnectionAttempt.Host)
                        break;

                    Debug.Log("[MainMenuManager] Server started. Starting local host client.");
                    bool clientStartAccepted = InstanceFinder.ClientManager.StartConnection("localhost");
                    if (!clientStartAccepted && _connectionAttempt == ConnectionAttempt.Host)
                    {
                        FailHostStart(
                            "로컬 호스트 클라이언트 연결 시작에 실패했습니다.",
                            stopStartedServer: true);
                    }
                    break;
                }
                // 서버 가동 도중 에러나 중지가 났을 때 처리
                case LocalConnectionState.Stopped:
                    if (_connectionAttempt == ConnectionAttempt.Host)
                        FailHostStart("호스트 서버를 시작하지 못했거나 연결이 중단되었습니다.");
                    break;
                default:
                    break;
            }
        }
        
        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                case LocalConnectionState.Started:
                    CancelConnectTimeout();
                    if (_connectionAttempt == ConnectionAttempt.Host)
                    {
                        Debug.Log($"[MainMenuManager] Host ready. Loading: {lobbyScene.Name}");
                        SceneLoadData sceneLoadData = new SceneLoadData(lobbyScene.Name)
                        {
                            ReplaceScenes = ReplaceOption.All
                        };
                        InstanceFinder.SceneManager.LoadGlobalScenes(sceneLoadData);
                    }
                    break;
                case LocalConnectionState.Stopped:
                    CancelConnectTimeout();
                    if (_connectionAttempt == ConnectionAttempt.Host)
                    {
                        FailHostStart(
                            "로컬 호스트 클라이언트 접속에 실패했습니다.",
                            stopStartedServer: true);
                    }
                    else if (_connectionAttempt == ConnectionAttempt.Client)
                    {
                        FailClientStart("서버에 접속할 수 없습니다.\n호스트가 열려 있는지 또는 IP 주소를 확인해 주세요.");
                    }
                    break;
            }
        }

        private bool TryBeginConnectionAttempt(ConnectionAttempt attempt)
        {
            if (_connectionAttempt != ConnectionAttempt.None)
                return false;

            uiManager.HideErrorMessage();
            uiManager.SavePlayerName();
            _connectionAttempt = attempt;
            uiManager.SetConnectionButtonsInteractable(false);
            uiManager.SetLoadingScreenActive(true);
            return true;
        }

        private void StartConnectTimeout()
        {
            CancelConnectTimeout();
            if (clientConnectTimeoutSeconds <= 0f)
                return;

            _connectTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            MonitorClientConnectTimeoutAsync(_connectTimeoutCts.Token).Forget();
        }

        private void CancelConnectTimeout()
        {
            if (_connectTimeoutCts == null)
                return;

            _connectTimeoutCts.Cancel();
            _connectTimeoutCts.Dispose();
            _connectTimeoutCts = null;
        }

        private async UniTaskVoid MonitorClientConnectTimeoutAsync(CancellationToken cancellationToken)
        {
            bool canceled = await UniTask.Delay(
                TimeSpan.FromSeconds(clientConnectTimeoutSeconds),
                cancellationToken: cancellationToken).SuppressCancellationThrow();

            if (canceled || _connectionAttempt != ConnectionAttempt.Client)
                return;

            FailClientStart(
                "서버 응답 시간이 초과되었습니다.\n방이 열려 있는지, IP 주소가 맞는지 확인해 주세요.",
                stopClientConnection: true);
        }

        private void FailHostStart(string reason, bool stopStartedServer = false)
        {
            CancelConnectTimeout();
            _connectionAttempt = ConnectionAttempt.None;
            uiManager.SetLoadingScreenActive(false);
            uiManager.SetConnectionButtonsInteractable(true);
            uiManager.ShowErrorMessage(reason);
            Debug.LogError($"[MainMenuManager] Host creation failed: {reason}");

            if (stopStartedServer && InstanceFinder.IsServerStarted)
                InstanceFinder.ServerManager.StopConnection(true);
        }

        private void FailClientStart(string reason, bool stopClientConnection = false)
        {
            CancelConnectTimeout();
            _connectionAttempt = ConnectionAttempt.None;
            uiManager.SetLoadingScreenActive(false);
            uiManager.SetConnectionButtonsInteractable(true);
            uiManager.ShowErrorMessage(reason);
            Debug.LogError($"[MainMenuManager] Client connection failed: {reason}");

            if (stopClientConnection && InstanceFinder.ClientManager != null)
                InstanceFinder.ClientManager.StopConnection();
        }
    }
}
