using System.Collections.Generic;

namespace Runtime.Shared
{
    public partial class NetworkSession
    {
        public const int MaxPlayerNameLength = 20;
        public const string PlayerNamePreferenceKey = "ProjectFallen.PlayerName";
        public RoomSettings RoomSettings { get; internal set; } = RoomSettings.Default;

        // Steam 연동 시 로컬 이름의 출처만 교체하고 로비 전달 경로는 유지합니다.
        public string LocalPlayerName => NormalizePlayerName(
            UnityEngine.PlayerPrefs.GetString(PlayerNamePreferenceKey, ""));

        public static string NormalizePlayerName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "";

            var result = new System.Text.StringBuilder(MaxPlayerNameLength);
            foreach (char character in name.Trim())
            {
                // 표시용 이름으로 TMP 태그나 줄바꿈을 전달하지 않습니다.
                if (char.IsControl(character) || character == '<' || character == '>')
                    continue;
                if (result.Length == MaxPlayerNameLength)
                    break;
                result.Append(character);
            }
            if (result.Length > 0 && char.IsHighSurrogate(result[result.Length - 1]))
                result.Length--;
            return result.ToString().Trim();
        }

        // 한 Connection이 여러 참가자를 제어할 수 있으므로 씬 진입 완료는 ClientId로 기록한다.
        private readonly HashSet<int> _loadedClientIds = new();
        private string _connectionEndMessage;
        private bool _isLeavingRoom;

        public void PrepareToLeaveRoom()
        {
            _isLeavingRoom = true;
            _connectionEndMessage = null;
        }

        public void RecordConnectionEnd(string message)
        {
            if (!_isLeavingRoom && string.IsNullOrEmpty(_connectionEndMessage))
                _connectionEndMessage = message;
        }

        public string ConsumeConnectionEndMessage()
        {
            string message = _connectionEndMessage;
            _connectionEndMessage = null;
            _isLeavingRoom = false;
            return message;
        }

        // 로비에서 받은 플레이어 정보 배열
        public PlayerInfo[] PlayerInfos { get; private set; }
        public GameSessionMode Mode { get; private set; } = GameSessionMode.Online;

        public string GetPlayerLabel(int playerId)
        {
            foreach (PlayerInfo player in PlayerInfos ?? System.Array.Empty<PlayerInfo>())
                if (player.PlayerId == playerId)
                    return player.IsBot ? player.PlayerName : $"P{player.PlayOrder + 1}";
            return $"P{playerId + 1}";
        }

        public string FormatBotReferences(string message)
        {
            if (string.IsNullOrEmpty(message)) return message;
            // 기존 카드 효과의 P{PlayerId+1} 문구에 내부 봇 ID가 노출되지 않게 합니다.
            foreach (PlayerInfo player in PlayerInfos ?? System.Array.Empty<PlayerInfo>())
                if (player.IsBot) message = message.Replace($"P{player.PlayerId + 1}", player.PlayerName);
            return message;
        }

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
                if (!PlayerInfos[i].IsBot && PlayerInfos[i].ControllerClientId == clientId)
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
                if (!PlayerInfos[i].IsBot && !_loadedClientIds.Contains(PlayerInfos[i].ControllerClientId))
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
                    if (!PlayerInfos[i].IsBot) uniqueClientIds.Add(PlayerInfos[i].ControllerClientId);

                return uniqueClientIds.Count;
            }
        }
    }
}
