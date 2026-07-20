using FishNet;
using FishNet.Managing.Scened;
using FishNet.Transporting;
using UnityEngine;

namespace Runtime.Bootstrap.Network
{
    /// <summary>
    /// 메인 메뉴에서 서버/클라이언트 시작을 중재하고, 
    /// 호스트 시작 시 지정된 다음 씬(예: 로비 씬 또는 게임플레이 씬)으로 글로벌 씬 전환을 관리하는 컴포넌트입니다.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Header("Scene Routing Configuration")]
        [Tooltip("호스트 구동 시 서버에서 모든 클라이언트를 강제 이동시킬 다음 씬 이름입니다. (향후 로비 씬으로 변경 가능)")]
        [SerializeField] private string nextSceneName = "GameScene";
        
        [Header("UI References")]
        [SerializeField] private GameObject loadingScreen;

        private void Start()
        {
            loadingScreen.SetActive(false);
            
            // 서버 연결 성공(Started) 상태 이벤트를 감지하기 위해 콜백을 이벤트에 구독합니다.
            InstanceFinder.ServerManager.OnServerConnectionState += OnServerConnectionState;
            InstanceFinder.ClientManager.OnClientConnectionState += OnClientConnetionState;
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
                InstanceFinder.ClientManager.OnClientConnectionState -= OnClientConnetionState;
            }
        }

        /// <summary>
        /// UI "Host 시작" 버튼에 바인딩할 퍼블릭 메서드입니다.
        /// </summary>
        public void ActionStartHost()
        {
            ShowLoadingOverlay();
            InstanceFinder.ServerManager.StartConnection();
            InstanceFinder.ClientManager.StartConnection();
        }

        /// <summary>
        /// UI "Client 시작" 버튼에 바인딩할 퍼블릭 메서드입니다.
        /// </summary>
        public void ActionStartClient()
        {
            ShowLoadingOverlay();
            
            // 클라이언트 접속 (서버 연결 완료 시 서버가 지정한 글로벌 씬으로 자동 이동함)
            InstanceFinder.ClientManager.StartConnection();
        }
        
        private void ShowLoadingOverlay()
        {
            loadingScreen.SetActive(true);
        }

        private void HideLoadingOverlay()
        {
            loadingScreen.SetActive(false);
        }

        /// <summary>
        /// FishNet 서버의 연결 상태 변화를 추적하는 콜백 함수입니다.
        /// </summary>
        private void OnServerConnectionState(ServerConnectionStateArgs args)
        {
            // [호스트용] 서버가 시작 완료되면 글로벌 씬 동기 전환 개시
            if (args.ConnectionState == LocalConnectionState.Started)
            {
                Debug.Log($"[MainMenuManager] Server started. Loading: {nextSceneName}");
                SceneLoadData sld = new SceneLoadData(nextSceneName);
                sld.ReplaceScenes = ReplaceOption.All;
                InstanceFinder.SceneManager.LoadGlobalScenes(sld);
            }
            // 서버 가동 도중 에러나 중지가 났을 때 처리
            else if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                HideLoadingOverlay();
                Debug.LogWarning("[MainMenuManager] Server connection failed or stopped.");
            }
        }
        
        private void OnClientConnetionState(ClientConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                HideLoadingOverlay();
                Debug.LogWarning("[MainMenuManager] Client connection stopped");
            }
        }
    }
}
