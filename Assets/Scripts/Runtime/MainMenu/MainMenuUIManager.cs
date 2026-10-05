using R3;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Runtime.Shared;

namespace Runtime.MainMenu
{
    public class MainMenuUIManager : MonoBehaviour
    {
        [Header("Button References")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private TMP_InputField serverAddressInput;
        [SerializeField] private TMP_InputField nicknameInput;
        
        [Header("UI References")]
        [SerializeField] private GameObject loadingScreen;
        
        public Observable<Unit> OnHostButtonClicked => hostButton.onClick.AsObservable();
        public Observable<Unit> OnJoinButtonClicked => joinButton.onClick.AsObservable();
        public string ServerAddress => serverAddressInput == null ? "localhost" : serverAddressInput.text.Trim();

        private void Awake()
        {
            nicknameInput.characterLimit = NetworkSession.MaxPlayerNameLength;
            nicknameInput.SetTextWithoutNotify(UnityEngine.PlayerPrefs.GetString(NetworkSession.PlayerNamePreferenceKey, ""));
        }

        public void SavePlayerName()
        {
            string name = NetworkSession.NormalizePlayerName(nicknameInput.text);
            nicknameInput.SetTextWithoutNotify(name);
            UnityEngine.PlayerPrefs.SetString(NetworkSession.PlayerNamePreferenceKey, name);
            UnityEngine.PlayerPrefs.Save();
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
        }
    }
}
