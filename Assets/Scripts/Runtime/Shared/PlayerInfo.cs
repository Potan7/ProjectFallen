namespace Runtime.Shared
{
    public enum GameSessionMode
    {
        Online,
        LocalHotseat
    }

    public struct PlayerInfo
    {
        public int PlayerId;
        public int ControllerClientId;
        public string PlayerName;
        public int PlayOrder;

        public PlayerInfo(
            int playerId,
            int controllerClientId,
            string playerName,
            int playOrder)
        {
            PlayerId = playerId;
            ControllerClientId = controllerClientId;
            PlayerName = playerName;
            PlayOrder = playOrder;
        }

        public PlayerInfo(int playerId, string playerName, int playOrder)
            : this(playerId, playerId, playerName, playOrder)
        {
        }

        public PlayerInfo(LobbyPlayerInfo lobbyPlayerInfo, int playOrder)
            : this(
                lobbyPlayerInfo.PlayerId,
                lobbyPlayerInfo.PlayerId,
                lobbyPlayerInfo.PlayerName,
                playOrder)
        {
        }
    }
    
    public struct LobbyPlayerInfo
    {
        public int PlayerId;
        public string PlayerName;
        public bool IsReady;
        public bool IsCardCatalogValid;


        public LobbyPlayerInfo(int playerId, string playerName)
        {
            PlayerId = playerId;
            PlayerName = playerName;
            IsReady = true; // 아직 Ready 기능이 없으므로 기본값을 true로 설정
            IsCardCatalogValid = false;
        }
    }
}
