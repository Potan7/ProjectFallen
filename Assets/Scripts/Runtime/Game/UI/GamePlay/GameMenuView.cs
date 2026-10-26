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
        [SerializeField] private OptionsWindow settingsWindow;
        [SerializeField] private Button encyclopediaButton;
        [SerializeField] private CardEncyclopediaWindow encyclopediaWindow;
        [SerializeField] private TextMeshProUGUI playerListText;
        [SerializeField] private GameLogWindowView gameLogWindow;
        [SerializeField] private GameObject reconnectWindow;
        [SerializeField] private TMP_Text reconnectText;
        [SerializeField] private Button cancelReconnectButton;
        public Observable<Unit> OnCancelReconnectClicked => cancelReconnectButton.onClick.AsObservable();

        public void SetReconnectWaiting(string names, bool isHost)
        {
            bool waiting = !string.IsNullOrEmpty(names);
            if (waiting) settingsWindow.Close();
            if (waiting) encyclopediaWindow.Close();
            reconnectWindow.SetActive(waiting);
            cancelReconnectButton.gameObject.SetActive(waiting && isHost);
            reconnectText.text = $"{names}\n재접속을 기다리고 있습니다.\n게임 진행이 일시 정지되었습니다.";
        }

        public Observable<Unit> OnLeaveGameClicked =>
            leaveGameButton.onClick.AsObservable();
        public bool IsOpen => menuWindow.activeSelf;

        private void Awake()
        {
            menuWindow.SetActive(false);
            reconnectWindow.SetActive(false);
            settingsWindow.gameObject.SetActive(false);
            settingsWindow.HandleEscape = false;
            encyclopediaWindow.gameObject.SetActive(false);
            encyclopediaWindow.HandleEscape = false;
            encyclopediaButton.onClick.AddListener(encyclopediaWindow.Open);
            resumeButton.onClick.AddListener(Close);
            settingsButton.onClick.AddListener(OpenSettings);
            logButton.onClick.AddListener(OpenLog);
        }

        public void Open(PlayerInfo[] players)
        {
            menuWindow.SetActive(true);
            settingsWindow.Close();
            UpdatePlayerList(players);
            encyclopediaWindow.Close();
        }

        public void Close()
        {
            menuWindow.SetActive(false);
            settingsWindow.Close();
            encyclopediaWindow.Close();
        }

        public bool TryCloseEncyclopedia()
        {
            if (!encyclopediaWindow.IsOpen) return false;
            encyclopediaWindow.Close();
            return true;
        }

        private void OpenSettings()
        {
            settingsWindow.Open();
        }

        public bool TryCloseSettings()
        {
            if (!settingsWindow.IsOpen) return false;
            if (settingsWindow.TryCloseDropdown()) return true;
            settingsWindow.Close();
            return true;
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
            encyclopediaButton.onClick.RemoveListener(encyclopediaWindow.Open);
            logButton.onClick.RemoveListener(OpenLog);
        }
    }
}
