using System.Collections.Generic;
using UnityEngine;

namespace Runtime.Game.Network
{
    public sealed class NetworkPlayerRegistry
    {
        private readonly Dictionary<int, NetworkPlayer> _players = new();

        public int Count => _players.Count;
        public int HumanClientCount
        {
            get
            {
                var clients = new HashSet<int>();
                foreach (NetworkPlayer player in _players.Values)
                    if (!player.IsBot && player.Owner.IsValid) clients.Add(player.Owner.ClientId);
                return clients.Count;
            }
        }

        public void Register(NetworkPlayer player)
        {
            if (player == null ||
                (!player.IsBot && !player.Owner.IsValid) ||
                player.PlayerId < 0)
                return;

            // Owner는 제어 Connection일 뿐이므로 Registry 키는 논리 PlayerId를 사용한다.
            int playerId = player.PlayerId;

            if (_players.TryGetValue(playerId, out NetworkPlayer current) && current == player)
                return;

            Unregister(playerId);

            _players[playerId] = player;

            UnityEngine.Debug.Log($"[NetworkPlayerRegistry] Player registered: {playerId}");
        }

        public void Unregister(NetworkPlayer player)
        {
            if (player == null)
                return;

            Unregister(player.PlayerId);
        }

        public void Unregister(int playerId)
        {
            if (!_players.TryGetValue(playerId, out NetworkPlayer player))
                return;

            _players.Remove(playerId);
            UnityEngine.Debug.Log($"[NetworkPlayerRegistry] Player unregistered: {playerId}");
        }

        public bool TryGet(int playerId, out NetworkPlayer player)
        {
            return _players.TryGetValue(playerId, out player);
        }

        public List<int> GetSortedPlayerIds()
        {
            var playerIds = new List<int>(_players.Keys);
            playerIds.Sort();
            return playerIds;
        }

        public bool TryGetHostPlayer(out NetworkPlayer hostPlayer)
        {
            List<int> playerIds = GetSortedPlayerIds();
            for (int i = 0; i < playerIds.Count; i++)
            {
                if (_players[playerIds[i]].Owner.IsLocalClient)
                {
                    hostPlayer = _players[playerIds[i]];
                    return true;
                }
            }

            hostPlayer = null;
            return false;
        }
    }
}
