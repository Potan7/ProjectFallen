using R3;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Runtime.MainMenu
{
    public class MainMenuUIManager : MonoBehaviour
    {
        [Header("Button References")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private TMP_InputField serverAddressInput;
        
        [Header("UI References")]
        [SerializeField] private GameObject loadingScreen;
        
        public Observable<Unit> OnHostButtonClicked => hostButton.onClick.AsObservable();
        public Observable<Unit> OnJoinButtonClicked => joinButton.onClick.AsObservable();
        public string ServerAddress => serverAddressInput == null ? "localhost" : serverAddressInput.text.Trim();

        public void SetLoadingScreenActive(bool isActive)
        {
            loadingScreen.SetActive(isActive);
        }

        public void SetConnectionButtonsInteractable(bool interactable)
        {
            hostButton.interactable = interactable;
            joinButton.interactable = interactable;
            if (serverAddressInput != null)
                serverAddressInput.interactable = interactable;
        }
    }
}
