namespace Runtime.Shared
{
    public struct PlayerInfo
    {
        public int PlayerId;
        public string PlayerName;
        public int PlayOrder;

        public PlayerInfo(int playerId, string playerName, int playOrder)
        {
            PlayerId = playerId;
            PlayerName = playerName;
            PlayOrder = playOrder;
        }

        public PlayerInfo(LobbyPlayerInfo lobbyPlayerInfo, int playOrder) : this(lobbyPlayerInfo.PlayerId, lobbyPlayerInfo.PlayerName, playOrder) {}
    }
    
    public struct LobbyPlayerInfo
    {
        public int PlayerId;
        public string PlayerName;
        public bool IsReady;


        public LobbyPlayerInfo(int playerId, string playerName)
        {
            PlayerId = playerId;
            PlayerName = playerName;
            IsReady = true; // 아직 Ready 기능이 없으므로 기본값을 true로 설정
        }
    }
}