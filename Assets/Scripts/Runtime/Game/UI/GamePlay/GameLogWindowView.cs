using System.Text;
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

        private readonly StringBuilder _logBuilder = new();

        private void Awake()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            window.SetActive(false);
            logText.SetText(EmptyMessage);
        }

        public void Append(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            if (_logBuilder.Length > 0)
                _logBuilder.AppendLine().AppendLine();

            _logBuilder.Append(message);
            logText.SetText(_logBuilder);
            if (window.activeInHierarchy)
                ScrollToLatest();
        }

        private void Open()
        {
            window.SetActive(true);
            ScrollToLatest();
        }

        private void Close() => window.SetActive(false);

        private void ScrollToLatest()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
            Canvas.ForceUpdateCanvases();
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
        }

        private void OnDestroy()
        {
            openButton.onClick.RemoveListener(Open);
            closeButton.onClick.RemoveListener(Close);
        }
    }
}
