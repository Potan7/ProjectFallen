using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Lobby.UI
{
    public class LobbyPlayerSlot : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Button kickButton;
        
        private bool _isReady;
        
        public int PlayerIndex { get; private set; }
        public event Action<int> KickButtonClicked;

        private void Awake()
        {
            kickButton.onClick.AddListener(OnKickButtonClicked);
        }

        private void OnDestroy()
        {
            kickButton.onClick.RemoveListener(OnKickButtonClicked);
        }
        
        public void SetPlayerInfo(string playerName, int playerIndex)
        {
            PlayerIndex = playerIndex;
            playerNameText.text = playerName;
        }

        public void SetReady(bool isReady)
        {
            _isReady = isReady;
            backgroundImage.color = isReady ? Color.yellow : Color.white;
        }

        public void SetKickButtonActive(bool isActive)
        {
            kickButton.gameObject.SetActive(isActive);
        }

        public void ResetValue()
        {
            playerNameText.text = string.Empty;
            backgroundImage.color = Color.white;
            _isReady = false;
        }

        private void OnKickButtonClicked()
        {
            KickButtonClicked?.Invoke(PlayerIndex);
        }

    }
}
