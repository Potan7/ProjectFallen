using System.Text;
using LitMotion;
using LitMotion.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class GameLogWindowView : MonoBehaviour
    {
        private const string EmptyMessage = "아직 기록된 행동이 없습니다.";

        [SerializeField] private Button openButton;
        [SerializeField] private GameObject window;
        [SerializeField] private Button closeButton;
        [SerializeField] private TextMeshProUGUI logText;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform panel;
        [SerializeField] private CanvasGroup windowGroup;
        [SerializeField] private TextMeshProUGUI recordCountText;
        [SerializeField] private Button latestButton;
        [SerializeField] private TextMeshProUGUI latestButtonText;

        private readonly StringBuilder _logBuilder = new();
        private int _recordCount;
        private int _unreadCount;
        private MotionHandle _openMotion;

        private bool IsAtLatest => scrollRect.content.rect.height <= scrollRect.viewport.rect.height + 1f ||
            scrollRect.verticalNormalizedPosition <= 0.02f;

        private void Awake()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            latestButton.onClick.AddListener(ScrollToLatest);
            scrollRect.onValueChanged.AddListener(OnScrollChanged);
            window.SetActive(false);
            logText.richText = true;
            logText.SetText($"<color=#8D9BB2>{EmptyMessage}</color>");
            recordCountText.SetText("기록 0개");
            latestButton.gameObject.SetActive(false);
        }

        public void Append(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            bool followLatest = window.activeInHierarchy && IsAtLatest;
            if (_recordCount > 0)
                _logBuilder.AppendLine().AppendLine();

            _recordCount++;
            AppendFormatted(message);
            logText.SetText(_logBuilder);
            recordCountText.SetText($"기록 {_recordCount}개");
            if (followLatest)
                ScrollToLatest();
            else
            {
                _unreadCount++;
                UpdateLatestButton();
            }
        }

        public void Open()
        {
            _openMotion.TryCancel();
            transform.SetAsLastSibling();
            window.SetActive(true);
            ScrollToLatest();
            windowGroup.alpha = 0f;
            panel.localScale = Vector3.one * 0.97f;
            _openMotion = LMotion.Create(0f, 1f, 0.18f)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .WithEase(Ease.OutCubic)
                .Bind(t =>
                {
                    windowGroup.alpha = t;
                    panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, t);
                }).AddTo(this);
        }

        public bool TryClose()
        {
            if (!window.activeSelf) return false;
            Close();
            return true;
        }

        private void Close()
        {
            _openMotion.TryCancel();
            window.SetActive(false);
            windowGroup.alpha = 1f;
            panel.localScale = Vector3.one;
        }

        private void ScrollToLatest()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
            Canvas.ForceUpdateCanvases();
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
            _unreadCount = 0;
            UpdateLatestButton();
        }

        private void OnScrollChanged(Vector2 position)
        {
            if (IsAtLatest) _unreadCount = 0;
            UpdateLatestButton();
        }

        private void UpdateLatestButton()
        {
            latestButton.gameObject.SetActive(window.activeInHierarchy && !IsAtLatest);
            latestButtonText.SetText(_unreadCount > 0 ? $"새 기록 {_unreadCount}개 · 최신으로" : "최신 기록으로");
        }

        private void AppendFormatted(string message)
        {
            int end = message.StartsWith("[") ? message.IndexOf(']') : -1;
            string category = end > 0 ? message.Substring(1, end - 1) : "기록";
            string body = end > 0 ? message.Substring(end + 1).TrimStart() : message;
            string color = category switch
            {
                "턴 시작" or "게임 종료" => "EACB88",
                "주사위" => "7DDDD4",
                "카드 사용" or "카드 획득" or "카드 버림" => "9BBEFF",
                "함정 설치" or "함정 발동" or "함정 소멸" => "F0A1A1",
                "이동" or "순간이동" or "밀려남" => "B9B6EF",
                _ => "ADB9CE",
            };
            _logBuilder.Append("<size=78%><color=#").Append(color).Append("><b>")
                .Append(EscapeMarkup(category)).Append("</b></color>  <color=#71829D>· ")
                .Append(_recordCount.ToString("D3")).Append("</color></size>\n")
                .Append(EscapeMarkup(body));
        }

        // 플레이어 이름이나 카드 문구가 TMP 서식으로 해석되지 않게 합니다.
        private static string EscapeMarkup(string text) => text.Replace("<", "<noparse><</noparse>");

        private void OnDestroy()
        {
            _openMotion.TryCancel();
            openButton.onClick.RemoveListener(Open);
            closeButton.onClick.RemoveListener(Close);
            latestButton.onClick.RemoveListener(ScrollToLatest);
            scrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        }
    }
}
