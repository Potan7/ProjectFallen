using Cysharp.Threading.Tasks;
using R3;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.MainMenu
{
    public class MainMenuUIManager : MonoBehaviour
    {
        [Header("Button References")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private TMP_InputField serverAddressInput;
        [SerializeField] private TMP_InputField nicknameInput;
        [SerializeField] private Button optionsButton;
        [SerializeField] private OptionsWindow optionsWindow;
        [SerializeField] private Button encyclopediaButton;
        [SerializeField] private CardEncyclopediaWindow encyclopediaWindow;

        [Header("Panel References")]
        [SerializeField] private MainMenuHostPanel hostPanel;

        [Header("UI References")]
        [SerializeField] private GameObject loadingScreen;
        [SerializeField] private GameObject errorPopup;
        [SerializeField] private TMP_Text errorMessageText;
        [SerializeField] private Button errorCloseButton;

        // 메인 메뉴의 호스트 시작 요청은 호스트 패널의 방 생성 버튼 이벤트를 중계합니다.
        public Observable<Unit> OnHostButtonClicked => hostPanel != null
            ? hostPanel.OnCreateRoomButtonClicked
            : (hostButton != null ? hostButton.onClick.AsObservable() : Observable.Empty<Unit>());

        public Observable<Unit> OnJoinButtonClicked => joinButton.onClick.AsObservable();
        public string ServerAddress => serverAddressInput == null ? "localhost" : serverAddressInput.text.Trim();

        private void Awake()
        {
            encyclopediaButton.onClick.AddListener(encyclopediaWindow.Open);
            encyclopediaWindow.gameObject.SetActive(false);
            optionsButton.onClick.AddListener(optionsWindow.Open);
            optionsWindow.gameObject.SetActive(false);
            nicknameInput.characterLimit = NetworkSession.MaxPlayerNameLength;
            nicknameInput.SetTextWithoutNotify(PlayerPrefs.GetString(NetworkSession.PlayerNamePreferenceKey, ""));

            if (hostButton != null && hostPanel != null)
            {
                hostButton.onClick.AddListener(() => hostPanel.Show().Forget());
            }

            if (errorCloseButton != null)
            {
                errorCloseButton.onClick.AddListener(HideErrorMessage);
            }

            HideErrorMessage();
        }

        public void ShowErrorMessage(string message)
        {
            if (errorMessageText != null)
                errorMessageText.text = message;
            if (errorPopup != null)
                errorPopup.SetActive(true);
        }

        public void HideErrorMessage()
        {
            if (errorPopup != null)
                errorPopup.SetActive(false);
        }

        public void SavePlayerName()
        {
            string name = NetworkSession.NormalizePlayerName(nicknameInput.text);
            nicknameInput.SetTextWithoutNotify(name);
            PlayerPrefs.SetString(NetworkSession.PlayerNamePreferenceKey, name);
            PlayerPrefs.Save();
        }

        public void SetLoadingScreenActive(bool isActive)
        {
            loadingScreen.SetActive(isActive);
        }

        public void SetConnectionButtonsInteractable(bool interactable)
        {
            hostButton.interactable = interactable;
            joinButton.interactable = interactable;
            nicknameInput.interactable = interactable;
            if (serverAddressInput != null)
                serverAddressInput.interactable = interactable;
            if (hostPanel != null)
                hostPanel.SetInteractable(interactable);
        }
    }
}
