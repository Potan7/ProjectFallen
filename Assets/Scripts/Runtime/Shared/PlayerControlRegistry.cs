using System.Collections.Generic;
using FishNet.Connection;

namespace Runtime.Shared
{
    public sealed class PlayerControlRegistry
    {
        private readonly Dictionary<int, int> _controllerByPlayerId = new();
        private readonly Dictionary<int, List<int>> _playersByControllerId = new();

        public void Configure(PlayerInfo[] playerInfos)
        {
            _controllerByPlayerId.Clear();
            _playersByControllerId.Clear();

            if (playerInfos == null)
                return;

            for (int i = 0; i < playerInfos.Length; i++)
            {
                PlayerInfo playerInfo = playerInfos[i];
                _controllerByPlayerId.Add(
                    playerInfo.PlayerId,
                    playerInfo.ControllerClientId);

                if (!_playersByControllerId.TryGetValue(
                        playerInfo.ControllerClientId,
                        out List<int> playerIds))
                {
                    playerIds = new List<int>();
                    _playersByControllerId.Add(
                        playerInfo.ControllerClientId,
                        playerIds);
                }

                playerIds.Add(playerInfo.PlayerId);
            }
        }

        public bool CanControl(NetworkConnection connection, int playerId)
        {
            return connection != null &&
                   connection.IsValid &&
                   CanControl(connection.ClientId, playerId);
        }

        public bool CanControl(int clientId, int playerId)
        {
            return _controllerByPlayerId.TryGetValue(
                       playerId,
                       out int controllerClientId) &&
                   controllerClientId == clientId;
        }

        public bool TryGetControllerClientId(
            int playerId,
            out int controllerClientId)
        {
            return _controllerByPlayerId.TryGetValue(
                playerId,
                out controllerClientId);
        }

        public IReadOnlyList<int> GetControlledPlayerIds(int clientId)
        {
            return _playersByControllerId.TryGetValue(
                clientId,
                out List<int> playerIds)
                ? playerIds
                : System.Array.Empty<int>();
        }
    }
}
