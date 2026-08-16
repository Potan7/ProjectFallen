using System;
using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using Potan.CoreUtils;
using Runtime.Shared;
using UnityEngine;
using VContainer;

namespace Runtime.Lobby.UI
{
    public class LobbyPlayerList : MonoBehaviour
    {
        [SerializeField] private LobbyPlayerSlot playerSlotPrefab;
        
        private LobbyNetworkManager _lobbyNetworkManager;
        
        private List<LobbyPlayerSlot> _playerSlots = new List<LobbyPlayerSlot>();
        
        [Inject]
        public void Initialize(LobbyNetworkManager lobbyNetworkManager)
        {
            _lobbyNetworkManager = lobbyNetworkManager;
            
            // Subscribe to player list updates
            _lobbyNetworkManager.PlayerInfos.OnChange += OnPlayerListChanged;
            
            UpdatePlayerList();
        }

        private void OnDestroy()
        {
            if (_lobbyNetworkManager != null)
            {
                _lobbyNetworkManager.PlayerInfos.OnChange -= OnPlayerListChanged;
            }

            for (int i = 0; i < _playerSlots.Count; i++)
                _playerSlots[i].KickButtonClicked -= OnKickButtonClicked;
        }

        private void OnPlayerListChanged(SyncListOperation op, int index, LobbyPlayerInfo oldItem, LobbyPlayerInfo newItem, bool asServer)
        {
            // 호스트는 서버 콜백만 받을 수 있으므로 모든 변경에서 현재 목록을 다시 그립니다.
            UpdatePlayerList();
        }

        private void UpdatePlayerList()
        {
            var playerInfos = _lobbyNetworkManager.PlayerInfos;
            for (int i = 0; i < playerInfos.Count; i++)
            {
                var playerInfo = playerInfos[i];
                if (i < _playerSlots.Count)
                {
                    _playerSlots[i].SetPlayerInfo(playerInfo.PlayerName, playerInfo.PlayerId);
                    _playerSlots[i].SetReady(playerInfo.IsReady);
                    _playerSlots[i].SetKickButtonActive(
                        _lobbyNetworkManager.CanKickPlayer(playerInfo.PlayerId));
                }
                else
                {
                    AddPlayerSlot(playerInfo, i);
                }
            }
            
            if (playerInfos.Count < _playerSlots.Count)
            {
                for (int i = _playerSlots.Count - 1; i >= playerInfos.Count; i--)
                {
                    _playerSlots[i].KickButtonClicked -= OnKickButtonClicked;
                    Destroy(_playerSlots[i].gameObject);
                    _playerSlots.RemoveAt(i);
                }
            }
        }

        private void AddPlayerSlot(LobbyPlayerInfo newItem, int index)
        {
            var slot = Instantiate(playerSlotPrefab, transform);
            slot.SetPlayerInfo(newItem.PlayerName, newItem.PlayerId);
            slot.SetReady(newItem.IsReady);
            slot.SetKickButtonActive(
                _lobbyNetworkManager.CanKickPlayer(newItem.PlayerId));
            slot.KickButtonClicked += OnKickButtonClicked;
            _playerSlots.Add(slot);
        }

        private void OnKickButtonClicked(int playerId)
        {
            _lobbyNetworkManager.KickPlayer(playerId);
        }
    }
}
