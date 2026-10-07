using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using Runtime.Shared;
using UnityEngine;
using VContainer;

namespace Runtime.Lobby.UI
{
    public class LobbyPlayerList : MonoBehaviour
    {
        [SerializeField] private LobbyPlayerSlot playerSlotPrefab;
        private LobbyNetworkManager _lobbyNetworkManager;
        private LobbyColorPicker _colorPicker;
        private readonly List<LobbyPlayerSlot> _playerSlots = new();
        [Inject]
        public void Initialize(LobbyNetworkManager lobbyNetworkManager, LobbyColorPicker colorPicker)
        {
            _lobbyNetworkManager = lobbyNetworkManager;
            _colorPicker = colorPicker;
            _lobbyNetworkManager.PlayerInfos.OnChange += OnPlayerListChanged;
            UpdatePlayerList();
        }
        private void OnDestroy()
        {
            if (_lobbyNetworkManager != null) _lobbyNetworkManager.PlayerInfos.OnChange -= OnPlayerListChanged;
            foreach (LobbyPlayerSlot slot in _playerSlots) Unsubscribe(slot);
        }
        private void OnPlayerListChanged(SyncListOperation operation, int index, LobbyPlayerInfo oldItem, LobbyPlayerInfo newItem, bool asServer) => UpdatePlayerList();
        private void UpdatePlayerList()
        {
            var players = _lobbyNetworkManager.PlayerInfos;
            for (int i = 0; i < players.Count; i++)
            {
                if (i == _playerSlots.Count)
                {
                    var slot = Instantiate(playerSlotPrefab, transform);
                    slot.KickButtonClicked += OnKickButtonClicked;
                    slot.ColorButtonClicked += OnColorButtonClicked;
                    _playerSlots.Add(slot);
                }
                LobbyPlayerInfo player = players[i];
                _playerSlots[i].SetPlayerInfo(player.PlayerName, player.PlayerId, player.PlayerColor, _lobbyNetworkManager.CanChangePlayerColor(player.PlayerId));
                _playerSlots[i].SetReady(player.IsReady);
                _playerSlots[i].SetKickButtonActive(_lobbyNetworkManager.CanKickPlayer(player.PlayerId));
            }
            for (int i = _playerSlots.Count - 1; i >= players.Count; i--)
            {
                Unsubscribe(_playerSlots[i]);
                Destroy(_playerSlots[i].gameObject);
                _playerSlots.RemoveAt(i);
            }
        }
        private void Unsubscribe(LobbyPlayerSlot slot)
        {
            slot.KickButtonClicked -= OnKickButtonClicked;
            slot.ColorButtonClicked -= OnColorButtonClicked;
        }
        private void OnColorButtonClicked(int playerId) => _colorPicker.Open(playerId);
        private void OnKickButtonClicked(int playerId) => _lobbyNetworkManager.KickPlayer(playerId);
    }
}