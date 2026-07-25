using System.Collections.Generic;

namespace Runtime.Shared
{
    public class NetworkSession
    {
        // 로드된 플레이어 ID Set
        private readonly HashSet<int> _loadedPlayerIds = new();

        // 로비에서 받은 플레이어 정보 배열
        public PlayerInfo[] PlayerInfos { get; private set; }

        internal void SetPlayerInfos(PlayerInfo[] playerInfos)
        {
            PlayerInfos = playerInfos;
            _loadedPlayerIds.Clear();
        }

        internal void SetLobbyPlayerInfos(IReadOnlyList<LobbyPlayerInfo> lobbyPlayerInfos)
        {
            PlayerInfo[] playerInfos = new PlayerInfo[lobbyPlayerInfos.Count];
            for (int i = 0; i < lobbyPlayerInfos.Count; i++)
            {
                playerInfos[i] = new PlayerInfo(lobbyPlayerInfos[i], i);
            }

            SetPlayerInfos(playerInfos);
        }

        /// <summary>
        /// 주어진 playerId가 현재 세션에서 예상되는 플레이어인지 확인합니다.
        /// </summary>
        public bool IsExpectedPlayer(int playerId)
        {
            if (PlayerInfos == null)
                return false;

            for (int i = 0; i < PlayerInfos.Length; i++)
            {
                if (PlayerInfos[i].PlayerId == playerId)
                    return true;
            }

            return false;
        }

        // 플레이어가 로드되었음을 표시하고, 이미 로드된 경우 false 반환
        internal bool MarkPlayerLoaded(int playerId)
        {
            return _loadedPlayerIds.Add(playerId);
        }

        /// <summary>
        /// 모든 플레이어가 로드되었는지 확인합니다.
        /// </summary>
        public bool AreAllPlayersLoaded()
        {
            if (PlayerInfos == null || PlayerInfos.Length == 0)
                return false;

            for (int i = 0; i < PlayerInfos.Length; i++)
            {
                if (!_loadedPlayerIds.Contains(PlayerInfos[i].PlayerId))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 로드된 플레이어 수를 가져옵니다.
        /// </summary>
        public int LoadedPlayerCount => _loadedPlayerIds.Count;
    }
}
