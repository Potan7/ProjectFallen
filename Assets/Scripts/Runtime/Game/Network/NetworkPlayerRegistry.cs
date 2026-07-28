using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace Runtime.Game.Network
{
    public sealed class NetworkPlayerRegistry
    {
        private readonly Dictionary<int, NetworkPlayer> _players = new();
        private readonly Dictionary<int, SyncVar<int>.OnChanged> _positionHandlers = new();

        public int Count => _players.Count;

        public void Register(NetworkPlayer player, System.Action<int, int, int, bool> onPositionChanged)
        {
            if (player == null ||
                !player.Owner.IsValid ||
                player.PlayerId < 0)
                return;

            // Owner는 제어 Connection일 뿐이므로 Registry 키는 논리 PlayerId를 사용한다.
            int playerId = player.PlayerId;

            if (_players.TryGetValue(playerId, out NetworkPlayer current) && current == player)
                return;

            Unregister(playerId);

            _players[playerId] = player;

            SyncVar<int>.OnChanged handler = (prev, next, asServer) =>
                onPositionChanged?.Invoke(playerId, prev, next, asServer);
            _positionHandlers[playerId] = handler;
            player.CurrentPosition.OnChange += handler;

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

            if (_positionHandlers.TryGetValue(playerId, out SyncVar<int>.OnChanged handler))
            {
                player.CurrentPosition.OnChange -= handler;
                _positionHandlers.Remove(playerId);
            }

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
    }
}
