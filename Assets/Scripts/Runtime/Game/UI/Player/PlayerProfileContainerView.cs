using System;
using System.Collections.Generic;
using UnityEngine;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.UI.Player
{
    public class PlayerProfileContainerView : MonoBehaviour
    {
        [SerializeField] private PlayerProfileView playerProfileViewPrefab;
        [SerializeField] private Transform playerProfileContainer;
        
        private readonly Dictionary<int, PlayerProfileView> _playerProfiles = new();

        public bool TryAddPlayerProfile(
            int playerId,
            string playerName,
            Color playerColor,
            Sprite profileImage,
            Action<int> onClicked,
            Action<int> onEmoteWheelRequested,
            Action<int> onEmoteSelected,
            Action<TrapCardDisplayData> onTrapHovered,
            Action<TrapCardDisplayData> onTrapExited)
        {
            if (playerProfileViewPrefab == null || playerProfileContainer == null)
            {
                Debug.LogError(
                    "[PlayerProfileContainerView] 프로필 프리팹과 컨테이너를 할당해야 합니다.",
                    this);
                return false;
            }

            if (_playerProfiles.ContainsKey(playerId))
            {
                Debug.LogWarning(
                    $"[PlayerProfileContainerView] 플레이어 {playerId}의 프로필이 이미 존재합니다.",
                    this);
                return false;
            }

            PlayerProfileView playerProfileView =
                Instantiate(playerProfileViewPrefab, playerProfileContainer);
            playerProfileView.Initialize(
                playerId,
                playerName,
                playerColor,
                profileImage,
                onClicked,
                onEmoteWheelRequested,
                onEmoteSelected,
                onTrapHovered,
                onTrapExited);
            _playerProfiles.Add(playerId, playerProfileView);
            return true;
        }

        public bool TryGetPlayerProfile(
            int playerId,
            out PlayerProfileView playerProfileView)
        {
            return _playerProfiles.TryGetValue(playerId, out playerProfileView);
        }

        public void RemovePlayerProfile(int playerId)
        {
            if (_playerProfiles.TryGetValue(
                    playerId,
                    out PlayerProfileView playerProfileView))
            {
                Destroy(playerProfileView.gameObject);
                _playerProfiles.Remove(playerId);
            }
        }
    }
}
