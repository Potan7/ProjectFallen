using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Lobby.UI
{
    public class LobbyPlayerSlot : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private Image backgroundImage;
        
        private bool _isReady;
        
        public int PlayerIndex { get; private set; }
        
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

        public void ResetValue()
        {
            playerNameText.text = string.Empty;
            backgroundImage.color = Color.white;
            _isReady = false;
        }

    }
}