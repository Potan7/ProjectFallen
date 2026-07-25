using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.MainMenu
{
    public class MainMenuUIManager : MonoBehaviour
    {
        [Header("Button References")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        
        [Header("UI References")]
        [SerializeField] private GameObject loadingScreen;
        
        public Observable<Unit> OnHostButtonClicked => hostButton.onClick.AsObservable();
        public Observable<Unit> OnJoinButtonClicked => joinButton.onClick.AsObservable();

        public void SetLoadingScreenActive(bool isActive)
        {
            loadingScreen.SetActive(isActive);
        }

        public void SetConnectionButtonsInteractable(bool interactable)
        {
            hostButton.interactable = interactable;
            joinButton.interactable = interactable;
        }
    }
}
