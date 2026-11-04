namespace Runtime.Shared
{
    using UnityEngine;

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
        public Color PlayerColor;
        public int PlayOrder;
        public bool IsBot;

        public PlayerInfo(
            int playerId,
            int controllerClientId,
            string playerName,
            int playOrder,
            Color? playerColor = null)
        {
            PlayerId = playerId;
            ControllerClientId = controllerClientId;
            PlayerName = playerName;
            PlayerColor = playerColor ?? PlayerColors.GetDefaultColor(playOrder);
            PlayOrder = playOrder;
            IsBot = false;
        }

        public PlayerInfo(int playerId, string playerName, int playOrder)
            : this(playerId, playerId, playerName, playOrder)
        {
        }

        public PlayerInfo(LobbyPlayerInfo lobbyPlayerInfo, int playOrder)
            : this(
                lobbyPlayerInfo.PlayerId,
                lobbyPlayerInfo.IsBot ? -1 : lobbyPlayerInfo.PlayerId,
                lobbyPlayerInfo.PlayerName,
                playOrder,
                lobbyPlayerInfo.PlayerColor)
        {
            IsBot = lobbyPlayerInfo.IsBot;
        }
    }
    
    public struct LobbyPlayerInfo
    {
        public int PlayerId;
        public string PlayerName;
        public Color PlayerColor;
        public bool IsReady;
        public bool IsCardCatalogValid;
        public bool IsBot;


        public LobbyPlayerInfo(int playerId, string playerName, Color? playerColor = null)
        {
            PlayerId = playerId;
            PlayerName = playerName;
            PlayerColor = playerColor ?? Color.white;
            IsReady = false;
            IsCardCatalogValid = false;
            IsBot = false;
        }
    }
}
