using System.Text;
using R3;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class GameMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject menuWindow;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button logButton;
        [SerializeField] private Button leaveGameButton;
        [SerializeField] private GameObject settingsWindow;
        [SerializeField] private TextMeshProUGUI playerListText;
        [SerializeField] private GameLogWindowView gameLogWindow;

        public Observable<Unit> OnLeaveGameClicked =>
            leaveGameButton.onClick.AsObservable();
        public bool IsOpen => menuWindow.activeSelf;

        private void Awake()
        {
            menuWindow.SetActive(false);
            settingsWindow?.SetActive(false);
            resumeButton.onClick.AddListener(Close);
            settingsButton.onClick.AddListener(OpenSettings);
            logButton.onClick.AddListener(OpenLog);
        }

        public void Open(PlayerInfo[] players)
        {
            menuWindow.SetActive(true);
            settingsWindow?.SetActive(false);
            UpdatePlayerList(players);
        }

        public void Close()
        {
            menuWindow.SetActive(false);
            settingsWindow?.SetActive(false);
        }

        private void OpenSettings()
        {
            if (settingsWindow != null)
                settingsWindow.SetActive(true);
        }

        private void OpenLog()
        {
            Close();
            gameLogWindow.Open();
        }

        private void UpdatePlayerList(PlayerInfo[] players)
        {
            var text = new StringBuilder();
            for (int i = 0; i < (players?.Length ?? 0); i++)
            {
                if (i > 0)
                    text.AppendLine();
                text.Append("P").Append(players[i].PlayerId + 1)
                    .Append("  ").Append(players[i].PlayerName);
            }

            playerListText.SetText(text);
        }

        private void OnDestroy()
        {
            resumeButton.onClick.RemoveListener(Close);
            settingsButton.onClick.RemoveListener(OpenSettings);
            logButton.onClick.RemoveListener(OpenLog);
        }
    }
}
