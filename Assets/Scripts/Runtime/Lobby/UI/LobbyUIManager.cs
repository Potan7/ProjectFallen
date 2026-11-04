using R3;
using UnityEngine;
using Runtime.Shared;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Lobby.UI
{
    public class LobbyUIManager : MonoBehaviour
    {
        // 필요한 UI
        // 1. 플레이어 리스트
        // 2. 준비 버튼
        // 3. 시작 버튼
        // 4. 로딩 화면
        // 5. 방 설정 화면
        // 6. 채팅창
        
        [SerializeField] private Button readyButton;
        [SerializeField] private Button startButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private Button encyclopediaButton;
        [SerializeField] private CardEncyclopediaWindow encyclopediaWindow;
        [SerializeField] private Button roomSettingsButton;
        [SerializeField] private LobbyRoomSettingScreen roomSettingsScreen;
        [SerializeField] private Button addBotButton;

        [Inject]
        public void Initialize(LobbyNetworkManager networkManager)
        {
            roomSettingsScreen.Initialize(networkManager);
            addBotButton.onClick.AddListener(networkManager.AddBot);
        }

        public void SetBotButtonState(bool isHost, bool canAdd)
        {
            addBotButton.gameObject.SetActive(isHost);
            addBotButton.interactable = canAdd;
        }

        private void Awake()
        {
            encyclopediaButton.onClick.AddListener(encyclopediaWindow.Open);
            encyclopediaWindow.gameObject.SetActive(false);
            roomSettingsButton.onClick.AddListener(roomSettingsScreen.Open);
        }
        
        [SerializeField] private GameObject loadingScreen;
        
        public Observable<Unit> OnReadyButtonClicked => readyButton.onClick.AsObservable();
        public Observable<Unit> OnStartButtonClicked => startButton.onClick.AsObservable();
        public Observable<Unit> OnExitButtonClicked => exitButton.onClick.AsObservable();
        
        public void SetStartButtonInteractable(bool isInteractable)
        {
            startButton.interactable = isInteractable;
        }
        
        public void SetStartButtonActive(bool isActive)
        {
            startButton.gameObject.SetActive(isActive);
        }
        
        public void SetLoadingScreenActive(bool isActive)
        {
            loadingScreen.SetActive(isActive);
        }
    }
}
