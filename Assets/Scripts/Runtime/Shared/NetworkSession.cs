using System.Collections.Generic;

namespace Runtime.Shared
{
    public class NetworkSession
    {
        // 한 Connection이 여러 참가자를 제어할 수 있으므로 씬 진입 완료는 ClientId로 기록한다.
        private readonly HashSet<int> _loadedClientIds = new();

        // 로비에서 받은 플레이어 정보 배열
        public PlayerInfo[] PlayerInfos { get; private set; }
        public GameSessionMode Mode { get; private set; } = GameSessionMode.Online;

        internal void SetPlayerInfos(
            PlayerInfo[] playerInfos,
            GameSessionMode mode = GameSessionMode.Online)
        {
            PlayerInfos = playerInfos;
            Mode = mode;
            _loadedClientIds.Clear();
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

        internal void SetLocalHotseatPlayerInfos(int controllerClientId, int playerCount)
        {
            PlayerInfo[] playerInfos = new PlayerInfo[playerCount];
            for (int i = 0; i < playerCount; i++)
            {
                playerInfos[i] = new PlayerInfo(
                    playerId: i,
                    controllerClientId,
                    playerName: $"Local Player {i + 1}",
                    playOrder: i);
            }

            SetPlayerInfos(playerInfos, GameSessionMode.LocalHotseat);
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

        public bool IsExpectedClient(int clientId)
        {
            if (PlayerInfos == null)
                return false;

            for (int i = 0; i < PlayerInfos.Length; i++)
            {
                if (PlayerInfos[i].ControllerClientId == clientId)
                    return true;
            }

            return false;
        }

        // 실제 접속자가 로드되었음을 표시하고, 이미 로드된 경우 false 반환
        internal bool MarkClientLoaded(int clientId)
        {
            return _loadedClientIds.Add(clientId);
        }

        /// <summary>
        /// 모든 플레이어가 로드되었는지 확인합니다.
        /// </summary>
        public bool AreAllClientsLoaded()
        {
            if (PlayerInfos == null || PlayerInfos.Length == 0)
                return false;

            for (int i = 0; i < PlayerInfos.Length; i++)
            {
                if (!_loadedClientIds.Contains(PlayerInfos[i].ControllerClientId))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 로드된 플레이어 수를 가져옵니다.
        /// </summary>
        public int LoadedClientCount => _loadedClientIds.Count;

        public int ExpectedClientCount
        {
            get
            {
                if (PlayerInfos == null)
                    return 0;

                var uniqueClientIds = new HashSet<int>();
                for (int i = 0; i < PlayerInfos.Length; i++)
                    uniqueClientIds.Add(PlayerInfos[i].ControllerClientId);

                return uniqueClientIds.Count;
            }
        }
    }
}
