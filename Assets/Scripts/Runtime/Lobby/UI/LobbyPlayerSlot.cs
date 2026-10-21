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
        [SerializeField] private Button colorButton;
        [SerializeField] private TMP_Text colorButtonText;
        public int PlayerIndex { get; private set; }
        public event Action<int> KickButtonClicked;
        public event Action<int> ColorButtonClicked;
        private void Awake()
        {
            kickButton.onClick.AddListener(OnKickButtonClicked);
            colorButton.onClick.AddListener(OnColorButtonClicked);
        }
        private void OnDestroy()
        {
            kickButton.onClick.RemoveListener(OnKickButtonClicked);
            colorButton.onClick.RemoveListener(OnColorButtonClicked);
        }
        public void SetPlayerInfo(string playerName, int playerId, Color color, bool canChangeColor)
        {
            PlayerIndex = playerId;
            playerNameText.text = playerName;
            colorButton.image.color = color;
            colorButton.interactable = canChangeColor;
            colorButtonText.text = canChangeColor ? "색 변경" : "색상";
            colorButtonText.color = color.grayscale < 0.5f ? Color.white : Color.black;
        }
        public void SetReady(bool isReady) => backgroundImage.color = isReady ? new Color(1f, 0.88f, 0.52f, 1f) : Color.white;
        public void SetKickButtonActive(bool isActive) => kickButton.gameObject.SetActive(isActive);
        public void ResetValue()
        {
            playerNameText.text = string.Empty;
            backgroundImage.color = Color.white;
            colorButton.interactable = false;
        }
        private void OnKickButtonClicked() => KickButtonClicked?.Invoke(PlayerIndex);
        private void OnColorButtonClicked() => ColorButtonClicked?.Invoke(PlayerIndex);
    }
}