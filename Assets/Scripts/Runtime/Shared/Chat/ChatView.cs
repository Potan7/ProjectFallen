using System.Collections.Generic;
using System.Text;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using R3;
using UnityEngine.EventSystems;

namespace Runtime.Shared.Chat
{
    public sealed class ChatView : MonoBehaviour, IPointerClickHandler
    {
        public event System.Action MessageReceived;
        public event System.Action MessageSent;
        public TMP_InputField InputField => chatInputField;
        private const int MaxVisibleMessages = 100;
        private const string EmptyMessage = "아직 대화가 없어요.\n먼저 인사를 건네보세요!";

        [SerializeField] private TextMeshProUGUI chatContentText;
        [SerializeField] private TMP_InputField chatInputField;
        [SerializeField] private Button sendButton;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Button unreadButton;
        [SerializeField] private TextMeshProUGUI unreadText;

        private ChatNetworkManager _chatNetworkManager;
        private readonly Queue<string> _messages = new();
        private readonly StringBuilder _chatHistory = new();
        private int _unreadCount;

        // 내용이 화면 안에 들어갈 때는 정규화 위치가 1이어도 최신 대화를 보고 있는 상태입니다.
        private bool IsAtLatest => scrollRect.content.rect.height <= scrollRect.viewport.rect.height + 1f ||
            scrollRect.verticalNormalizedPosition <= 0.05f;

        public event System.Action OnChatViewClicked;
        
        [Inject]
        public void Initialize(ChatNetworkManager chatNetworkManager)
        {
            _chatNetworkManager = chatNetworkManager;
            _chatNetworkManager.OnChatMessageReceived
                .Subscribe(this, (message, chat) => chat.AddChatMessage(
                    message.SenderName, message.Message,
                    message.SenderClientId == chat._chatNetworkManager.LocalConnection.ClientId,
                    message.PlayerColor))
                .AddTo(destroyCancellationToken);
        }

        private void Awake()
        {
            sendButton.onClick.AddListener(OnSendButtonClicked);
            chatInputField.onSubmit.AddListener(OnInputSubmitted);
            unreadButton.onClick.AddListener(ScrollToLatest);
            scrollRect.onValueChanged.AddListener(OnScrollChanged);
            chatInputField.characterLimit = ChatNetworkManager.MaxChatMessageLength;
            chatInputField.lineType = TMP_InputField.LineType.SingleLine;
            chatContentText.SetText(EmptyMessage);
            sendButton.interactable = false;
            ClearUnread();
        }

        private void Update()
        {
            sendButton.interactable = _chatNetworkManager != null &&
                _chatNetworkManager.CanSendChat && !string.IsNullOrWhiteSpace(chatInputField.text);
        }

        private void OnInputSubmitted(string _) => OnSendButtonClicked();

        private void OnSendButtonClicked()
        {
            if (_chatNetworkManager == null || !_chatNetworkManager.SendChatMessage(chatInputField.text))
                return;

            chatInputField.SetTextWithoutNotify(string.Empty);
            MessageSent?.Invoke();
            if (chatInputField.gameObject.activeInHierarchy)
                chatInputField.ActivateInputField();
        }

        public void AddChatMessage(string user, string message, bool isLocal = false, Color? playerColor = null)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            MessageReceived?.Invoke();
            RebuildLayout();
            bool followLatest = IsAtLatest;
            string nameColor = ColorUtility.ToHtmlStringRGB(playerColor ?? Color.white);
            string ownLabel = isLocal ? " · 나" : "";
            _messages.Enqueue(
                $"<color=#{nameColor}><b>{EscapeMarkup(user)}{ownLabel}</b></color>\n{EscapeMarkup(message)}");
            if (_messages.Count > MaxVisibleMessages)
                _messages.Dequeue();

            _chatHistory.Clear();
            foreach (string entry in _messages)
            {
                if (_chatHistory.Length > 0)
                    _chatHistory.Append("\n\n");
                _chatHistory.Append(entry);
            }
            chatContentText.SetText(_chatHistory);

            // 지난 대화를 읽고 있을 때는 새 메시지로 스크롤을 빼앗지 않습니다.
            if (followLatest)
                ScrollToLatest();
            else
            {
                RebuildLayout();
                _unreadCount++;
                unreadText.SetText("새 메시지 {0}개 ↓", _unreadCount);
                unreadButton.gameObject.SetActive(true);
            }
        }

        private void RebuildLayout()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
            Canvas.ForceUpdateCanvases();
        }

        private void ScrollToLatest()
        {
            RebuildLayout();
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
            ClearUnread();
        }

        private void OnScrollChanged(Vector2 _)
        {
            if (_unreadCount > 0 && IsAtLatest)
                ClearUnread();
        }

        private void ClearUnread()
        {
            _unreadCount = 0;
            unreadButton.gameObject.SetActive(false);
        }

        // 사용자 입력이 TMP 스타일 태그로 해석되지 않도록 표시용 괄호로 치환합니다.
        private static string EscapeMarkup(string text) =>
            (text ?? string.Empty).Replace('<', '‹').Replace('>', '›');

        private void OnDestroy()
        {
            sendButton.onClick.RemoveListener(OnSendButtonClicked);
            chatInputField.onSubmit.RemoveListener(OnInputSubmitted);
            unreadButton.onClick.RemoveListener(ScrollToLatest);
            scrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            OnChatViewClicked?.Invoke();
            FocusInputField();
        }

        public void FocusInputField()
        {
            if (chatInputField == null || !chatInputField.gameObject.activeInHierarchy)
                return;

            FocusInputFieldAsync().Forget();
        }

        private async UniTaskVoid FocusInputFieldAsync()
        {
            if (await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: destroyCancellationToken).SuppressCancellationThrow())
                return;

            if (chatInputField == null || !chatInputField.gameObject.activeInHierarchy)
                return;

            chatInputField.Select();
            chatInputField.ActivateInputField();
            chatInputField.MoveTextEnd(false);
        }
    }
}
