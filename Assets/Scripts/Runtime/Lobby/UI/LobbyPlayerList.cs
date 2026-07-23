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
        }

        private void OnPlayerListChanged(SyncListOperation op, int index, PlayerInfo oldItem, PlayerInfo newItem, bool asServer)
        {
            if (asServer) return; // Only handle client-side updates
            DevLog.LogColor($"Player list changed: {op} at index {index}.", Color.green, this);

            if (op == SyncListOperation.Complete)
            {
                UpdatePlayerList();
            }
            // ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
            // switch (op)
            // {
            //     case SyncListOperation.Add:
            //         AddPlayerSlot(newItem, index);
            //         break;
            //     case SyncListOperation.RemoveAt:
            //         RemovePlayerSlot(oldItem, index);
            //         break;
            // }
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
                    Destroy(_playerSlots[i].gameObject);
                    _playerSlots.RemoveAt(i);
                }
            }
        }

        private void RemovePlayerSlot(PlayerInfo oldItem, int index)
        {
            for (int i = 0; i < _playerSlots.Count; i++)
            {
                if (_playerSlots[i].PlayerIndex == oldItem.PlayerId)
                {
                    Destroy(_playerSlots[i].gameObject);
                    _playerSlots.RemoveAt(i);
                    break;
                }
            }
        }

        private void AddPlayerSlot(PlayerInfo newItem, int index)
        {
            var slot = Instantiate(playerSlotPrefab, transform);
            slot.SetPlayerInfo(newItem.PlayerName, newItem.PlayerId);
            _playerSlots.Add(slot);
        }
    }
}