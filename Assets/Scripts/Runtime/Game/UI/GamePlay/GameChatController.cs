using Cysharp.Threading.Tasks;
using R3;
using Runtime.Shared.Chat;
using Runtime.Shared.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class GameChatController : MonoBehaviour
    {
        private const double MessageDisplaySeconds = 5;
        [SerializeField] private ChatView chatView;
        [SerializeField] private GameObject inputBar;
        [SerializeField] private CanvasGroup messagePanel;
        [SerializeField] private RectTransform hoverRegion;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform messageScroll;
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.2f;
        [SerializeField] private Image[] messageBackgrounds;
        [SerializeField, Range(0f, 1f)] private float backgroundOpacity = 0.7f;

        private InputSystemManager _inputSystem;
        private double _visibleUntil = double.NegativeInfinity;
        private bool _messagesVisible;
        private bool _hoverReady;
        private float _messageScrollBottom;
        public bool IsEditing { get; private set; }

        [Inject]
        public void Initialize(InputSystemManager inputSystem)
        {
            _inputSystem = inputSystem;
            inputSystem.OnChatPressed.Subscribe(this, (_, chat) => chat.OpenInput())
                .AddTo(destroyCancellationToken);
        }

        private void Awake()
        {
            _messageScrollBottom = messageScroll.offsetMin.y;
            chatView.MessageReceived += ShowMessages;
            chatView.MessageSent += CloseInput;
            chatView.OnChatViewClicked += OpenInput;
            
            chatView.InputField.restoreOriginalTextOnEscape = false;
            SetInputVisible(false);
            SetBackgroundHovered(false);
            messagePanel.alpha = 0f;
            SetMessagesVisible(false);
        }

        private void Start()
        {
            // 자식 ChatView의 Awake가 실행된 뒤 숨겨 입력과 수신 구독을 유지합니다.
            if (!_messagesVisible)
                messagePanel.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_inputSystem == null)
                return;
            if (IsEditing && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseInput();

            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            bool hovering = RectTransformUtility.RectangleContainsScreenPoint(
                hoverRegion, _inputSystem.GetMousePosition(), eventCamera);
            if (!hovering)
                _hoverReady = true;
            bool hoverShowsChat = hovering && _hoverReady;
            if (hoverShowsChat)
                _visibleUntil = Time.unscaledTimeAsDouble + MessageDisplaySeconds;
            SetBackgroundHovered(hovering);
            SetMessagesVisible(IsEditing || hoverShowsChat || Time.unscaledTimeAsDouble < _visibleUntil);
            UpdateFade(Time.unscaledDeltaTime);
        }

        public void OpenInput()
        {
            if (IsEditing || _inputSystem == null)
                return;
            IsEditing = true;
            _inputSystem.SetChatInputActive(true);
            _hoverReady = true;
            SetMessagesVisible(true);
            SetInputVisible(true);
            FocusInputNextFrameAsync().Forget();
        }

        private async UniTaskVoid FocusInputNextFrameAsync()
        {
            // 채팅을 여는 T 키가 입력 내용에 섞이지 않도록 다음 프레임에 포커스를 줍니다.
            if (await UniTask.DelayFrame(1, cancellationToken: destroyCancellationToken).SuppressCancellationThrow())
                return;
            if (!IsEditing)
                return;
            chatView.InputField.Select();
            chatView.InputField.ActivateInputField();
            chatView.InputField.MoveTextEnd(false);
        }

        public void CloseInput()
        {
            if (!IsEditing)
                return;
            IsEditing = false;
            string draft = chatView.InputField.text;
            chatView.InputField.DeactivateInputField();
            chatView.InputField.SetTextWithoutNotify(draft);
            SetInputVisible(false);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == chatView.InputField.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            _inputSystem.SetChatInputActive(false);
            ShowMessages();
        }

        private void SetInputVisible(bool visible)
        {
            ScrollRect scroll = messageScroll.GetComponent<ScrollRect>();
            bool followLatest = scroll.content.rect.height <= scroll.viewport.rect.height + 1f ||
                scroll.verticalNormalizedPosition <= 0.05f;
            inputBar.SetActive(visible);
            Vector2 offset = messageScroll.offsetMin;
            offset.y = _messageScrollBottom + (visible ? 84f : 0f);
            messageScroll.offsetMin = offset;
            Canvas.ForceUpdateCanvases();
            if (followLatest)
                scroll.verticalNormalizedPosition = 0f;
        }

        private void ShowMessages()
        {
            _hoverReady = true;
            _visibleUntil = Time.unscaledTimeAsDouble + MessageDisplaySeconds;
            SetMessagesVisible(true);
        }

        private void SetMessagesVisible(bool visible)
        {
            // 호버 영역의 좌표는 유지하고, 표시할 때만 창을 다시 활성화합니다.
            _messagesVisible = visible;
            if (visible)
                messagePanel.gameObject.SetActive(true);
            messagePanel.interactable = visible;
            messagePanel.blocksRaycasts = visible;
        }

        private void SetBackgroundHovered(bool hovering)
        {
            foreach (Image background in messageBackgrounds)
            {
                Color color = background.color;
                color.a = hovering ? 1f : backgroundOpacity;
                background.color = color;
            }
        }

        private void UpdateFade(float deltaTime)
        {
            messagePanel.alpha = Mathf.MoveTowards(messagePanel.alpha, _messagesVisible ? 1f : 0f,
                deltaTime / Mathf.Max(fadeDuration, 0.01f));
            if (!_messagesVisible && messagePanel.alpha == 0f)
                messagePanel.gameObject.SetActive(false);
        }

        private void OnDisable() => CloseInput();

        private void OnDestroy()
        {
            chatView.MessageReceived -= ShowMessages;
            chatView.MessageSent -= CloseInput;
            chatView.OnChatViewClicked -= OpenInput;
        }
    }
}
