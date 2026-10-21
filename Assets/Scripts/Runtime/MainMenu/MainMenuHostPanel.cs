using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.MainMenu
{
    public class MainMenuHostPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private Button exitButton;

        private Image _backgroundImage;

        public Observable<Unit> OnCreateRoomButtonClicked =>
            createRoomButton != null ? createRoomButton.onClick.AsObservable() : Observable.Empty<Unit>();

        private void Awake()
        {
            _backgroundImage = GetComponent<Image>();
            
            if (_backgroundImage != null)
                _backgroundImage.enabled = false;
            
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            if (exitButton != null)
            {
                exitButton.onClick.AddListener(Hide);
            }
        }
        
        public async UniTaskVoid Show()
        {
            if (_backgroundImage != null)
                _backgroundImage.enabled = true;
            
            await LMotion.Create(0f, 1f, 0.5f)
                .WithEase(Ease.InOutSine)
                .BindToAlpha(canvasGroup)
                .AddTo(this);
            
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }
        
        public async void Hide()
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            
            await LMotion.Create(1f, 0f, 0.5f)
                .WithEase(Ease.InOutSine)
                .BindToAlpha(canvasGroup)
                .AddTo(this);
            
            if (_backgroundImage != null)
                _backgroundImage.enabled = false;
        }

        public void SetInteractable(bool interactable)
        {
            if (createRoomButton != null)
                createRoomButton.interactable = interactable;
            if (exitButton != null)
                exitButton.interactable = interactable;
        }
    }
}
