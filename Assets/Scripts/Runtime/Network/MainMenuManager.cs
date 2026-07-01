using FishNet;
using FishNet.Managing.Scened;
using UnityEngine;

namespace ProjectFallen.Runtime.Network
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

        private void Start()
        {
            // 서버 연결 성공(Started) 상태 이벤트를 감지하기 위해 콜백을 이벤트에 구독합니다.
            if (InstanceFinder.ServerManager != null)
            {
                InstanceFinder.ServerManager.OnServerConnectionState += OnServerConnectionState;
            }
        }

        private void OnDestroy()
        {
            // 메모리 누수 방지를 위해 수명주기가 끝날 때 이벤트를 안전하게 해제합니다.
            if (InstanceFinder.ServerManager != null)
            {
                InstanceFinder.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            }
        }

        /// <summary>
        /// UI "Host 시작" 버튼에 바인딩할 퍼블릭 메서드입니다.
        /// </summary>
        public void ActionStartHost()
        {
            if (InstanceFinder.ServerManager == null || InstanceFinder.ClientManager == null)
            {
                Debug.LogError("[MainMenuManager] FishNet ServerManager/ClientManager is missing!");
                return;
            }

            Debug.Log("[MainMenuManager] ActionStartHost clicked. Starting server and joining as local client...");
            
            // 1. 서버 구동
            InstanceFinder.ServerManager.StartConnection();
            // 2. 로컬 클라이언트 접속
            InstanceFinder.ClientManager.StartConnection();
        }

        /// <summary>
        /// UI "Client 시작" 버튼에 바인딩할 퍼블릭 메서드입니다.
        /// </summary>
        public void ActionStartClient()
        {
            if (InstanceFinder.ClientManager == null)
            {
                Debug.LogError("[MainMenuManager] FishNet ClientManager is missing!");
                return;
            }

            Debug.Log("[MainMenuManager] ActionStartClient clicked. Connecting to host...");
            
            // 클라이언트 접속 (서버 연결 완료 시 서버가 지정한 글로벌 씬으로 자동 이동함)
            InstanceFinder.ClientManager.StartConnection();
        }

        /// <summary>
        /// FishNet 서버의 연결 상태 변화를 추적하는 콜백 함수입니다.
        /// </summary>
        private void OnServerConnectionState(FishNet.Transporting.ServerConnectionStateArgs args)
        {
            // 서버가 완전하게 켜진(Started) 즉시 실행됩니다.
            if (args.ConnectionState == FishNet.Transporting.LocalConnectionState.Started)
            {
                Debug.Log($"[MainMenuManager] Server connection started. Loading global scene: {nextSceneName}");
                
                // SceneLoadData를 빌드하여 FishNet SceneManager를 통한 글로벌 네트워크 씬 전환을 명령합니다.
                // 이 호출 한 번으로 호스트 본인 및 앞으로 들어올 게스트 클라이언트들 모두가 동일한 글로벌 씬을 로드하게 됩니다.
                SceneLoadData sld = new SceneLoadData(nextSceneName);
                
                // [기존 씬 언로드 설정]: 기본값인 Additive 모드 대신, 기존 메인 메뉴 씬을 정리(Unload)하고 
                // 새 게임 씬만 남겨두도록 Replace(Single) 모드로 설정합니다.
                sld.ReplaceScenes = ReplaceOption.All;
                
                InstanceFinder.SceneManager.LoadGlobalScenes(sld);
            }
        }
    }
}
