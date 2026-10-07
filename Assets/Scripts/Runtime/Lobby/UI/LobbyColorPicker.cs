using FishNet.Object.Synchronizing;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Lobby.UI
{
    public sealed class LobbyColorPicker : MonoBehaviour
    {
        [SerializeField] private GameObject window;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] colorButtons;
        [SerializeField] private TMP_Text[] colorLabels;
        [SerializeField] private TMP_Text statusText;
        private LobbyNetworkManager _networkManager;
        private readonly UnityAction[] _clickHandlers = new UnityAction[PlayerColors.Count];
        private int _playerId;
        private bool _pending;

        [Inject]
        public void Initialize(LobbyNetworkManager networkManager)
        {
            _networkManager = networkManager;
            networkManager.PlayerInfos.OnChange += OnPlayersChanged;
            networkManager.ColorChangeCompleted += OnColorChangeCompleted;
        }
        private void Awake()
        {
            for (int i = 0; i < PlayerColors.Count; i++)
            {
                int index = i;
                _clickHandlers[i] = () => SelectColor(index);
                colorButtons[i].onClick.AddListener(_clickHandlers[i]);
                colorButtons[i].image.color = PlayerColors.GetColor(i);
            }
            closeButton.onClick.AddListener(Close);
            window.SetActive(false);
        }
        private void Update()
        {
            if (window.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }
        public void Open(int playerId)
        {
            if (!_networkManager.CanChangePlayerColor(playerId)) return;
            _playerId = playerId;
            _pending = false;
            statusText.text = "사용 중인 색은 선택할 수 없어요.";
            window.SetActive(true);
            Refresh();
        }
        private void Close() => window.SetActive(false);
        private void SelectColor(int index)
        {
            if (_pending || !_networkManager.CanSelectPlayerColor(_playerId, index)) return;
            _pending = true;
            statusText.text = "적용 중...";
            Refresh();
            if (!_networkManager.ChangePlayerColor(index)) OnColorChangeCompleted(false);
        }
        private void OnColorChangeCompleted(bool success)
        {
            _pending = false;
            if (success) Close();
            else
            {
                statusText.text = "색을 변경하지 못했어요. 다시 선택해주세요.";
                Refresh();
            }
        }
        private void OnPlayersChanged(SyncListOperation operation, int index, LobbyPlayerInfo oldItem, LobbyPlayerInfo newItem, bool asServer)
        {
            if (window.activeSelf) Refresh();
        }
        private void Refresh()
        {
            int selected = -1;
            foreach (LobbyPlayerInfo player in _networkManager.PlayerInfos)
                if (player.PlayerId == _playerId) selected = PlayerColors.IndexOf(player.PlayerColor);
            for (int i = 0; i < PlayerColors.Count; i++)
            {
                bool available = _networkManager.CanSelectPlayerColor(_playerId, i);
                colorButtons[i].interactable = available && !_pending;
                colorLabels[i].text = PlayerColors.GetName(i) + (i == selected ? "\n선택됨" : available ? "" : "\n사용 중");
            }
        }
        private void OnDestroy()
        {
            if (_networkManager != null)
            {
                _networkManager.PlayerInfos.OnChange -= OnPlayersChanged;
                _networkManager.ColorChangeCompleted -= OnColorChangeCompleted;
            }
            for (int i = 0; i < PlayerColors.Count; i++) colorButtons[i].onClick.RemoveListener(_clickHandlers[i]);
            closeButton.onClick.RemoveListener(Close);
        }
    }
}
