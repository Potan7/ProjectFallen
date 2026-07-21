using Cysharp.Threading.Tasks;
using Eflatun.SceneReference;
using FishNet;
using FishNet.Managing.Scened;
using FishNet.Transporting;
using R3;
using UnityEngine;

namespace Runtime.MainMenu
{
    /// <summary>
    /// 메인 메뉴에서 서버/클라이언트 시작을 중재하고, 
    /// 호스트 시작 시 지정된 다음 씬(예: 로비 씬 또는 게임플레이 씬)으로 글로벌 씬 전환을 관리하는 컴포넌트입니다.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Scene Routing Configuration")]
        [SerializeField]
        private SceneReference lobbyScene;
        
        [Header("UI References")]
        [SerializeField] private MainMenuUIManager uiManager;

        private void Start()
        {
            uiManager.OnHostButtonClicked
                .Subscribe(this, (_, man) => man.ActionStartHost())
                .AddTo(destroyCancellationToken);
            
            uiManager.OnJoinButtonClicked
                .Subscribe(this, (_, man) => man.ActionStartClient())
                .AddTo(destroyCancellationToken);

            uiManager.SetLoadingScreenActive(false);
            
            // 서버 연결 성공(Started) 상태 이벤트를 감지하기 위해 콜백을 이벤트에 구독합니다.
            InstanceFinder.ServerManager.OnServerConnectionState += OnServerConnectionState;
            InstanceFinder.ClientManager.OnClientConnectionState += OnClientConnectionState;
        }

        private void OnDestroy()
        {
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
            uiManager.SetLoadingScreenActive(true);
            InstanceFinder.ServerManager.StartConnection();
            InstanceFinder.ClientManager.StartConnection();
        }

        public void ActionStartClient()
        {
            uiManager.SetLoadingScreenActive(true);
            
            // 클라이언트 접속 (서버 연결 완료 시 서버가 지정한 글로벌 씬으로 자동 이동함)
            InstanceFinder.ClientManager.StartConnection();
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
                    Debug.Log($"[MainMenuManager] Server started. Loading: {lobbyScene.Name}");
                    SceneLoadData sld = new SceneLoadData(lobbyScene.Name);
                    sld.ReplaceScenes = ReplaceOption.All;
                    InstanceFinder.SceneManager.LoadGlobalScenes(sld);
                    break;
                }
                // 서버 가동 도중 에러나 중지가 났을 때 처리
                case LocalConnectionState.Stopped:
                    uiManager.SetLoadingScreenActive(false);
                    Debug.LogWarning("[MainMenuManager] Server connection failed or stopped.");
                    break;
                default:
                    break;
            }
        }
        
        private void OnClientConnectionState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                uiManager.SetLoadingScreenActive(false);
                Debug.LogWarning("[MainMenuManager] Client connection stopped");
            }
        }
    }
}
