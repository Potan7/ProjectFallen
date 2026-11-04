using System;
using System.Collections.Generic;
using FishNet.Connection;
using UnityEngine;

namespace Runtime.Shared
{
    public partial class NetworkSession
    {
        public const string ReconnectTokenPreferenceKey = "ProjectFallen.ReconnectToken";
        private readonly Dictionary<int, string> _reconnectTokens = new();
        private readonly HashSet<int> _disconnectedPlayers = new();
        private readonly Dictionary<int, int> _reconnectingPlayers = new();
        private readonly Dictionary<int, NetworkConnection> _launchConnections = new();
        private string _localReconnectToken;
        public string LocalReconnectToken => _localReconnectToken ?? PlayerPrefs.GetString(ReconnectTokenPreferenceKey, "");

        public void SaveLocalReconnectToken(string token)
        {
            _localReconnectToken = token;
            PlayerPrefs.SetString(ReconnectTokenPreferenceKey, token);
            PlayerPrefs.Save();
        }

        public void CaptureLaunchConnections(IEnumerable<NetworkConnection> connections)
        {
            _launchConnections.Clear();
            foreach (NetworkConnection connection in connections)
                if (IsExpectedClient(connection.ClientId)) _launchConnections[connection.ClientId] = connection;
        }

        public bool TryAuthorizeLaunchConnection(NetworkConnection connection, out int playerId)
        {
            playerId = -1;
            if (connection is not { IsValid: true, IsActive: true } ||
                !_launchConnections.TryGetValue(connection.ClientId, out NetworkConnection original) ||
                !ReferenceEquals(original, connection)) return false;
            foreach (PlayerInfo player in PlayerInfos ?? Array.Empty<PlayerInfo>())
                if (!player.IsBot && player.ControllerClientId == connection.ClientId && !_disconnectedPlayers.Contains(player.PlayerId))
                {
                    playerId = player.PlayerId;
                    return true;
                }
            return false;
        }
        private double _pauseStartedAt;
        private double _pausedSeconds;
        public event Action ReconnectStateChanged;
        public bool IsWaitingForReconnect { get; private set; }
        public double GameTime => (IsWaitingForReconnect ? _pauseStartedAt : Time.realtimeSinceStartupAsDouble) - _pausedSeconds;

        public string IssueReconnectToken(int playerId)
        {
            if (!_reconnectTokens.TryGetValue(playerId, out string token))
            {
                // 키는 해당 참가자에게만 전달하며 닉네임이나 접속 IP를 인증 수단으로 쓰지 않습니다.
                token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                _reconnectTokens.Add(playerId, token);
            }
            return token;
        }

        public bool MarkDisconnected(int clientId)
        {
            _launchConnections.Remove(clientId);
            bool changed = false;
            foreach (PlayerInfo player in PlayerInfos ?? Array.Empty<PlayerInfo>())
                if (!player.IsBot && player.ControllerClientId == clientId)
                {
                    changed |= _disconnectedPlayers.Add(player.PlayerId);
                    _reconnectingPlayers.Remove(player.PlayerId);
                }
            _loadedClientIds.Remove(clientId);
            if (changed) SetWaitingForReconnect(true);
            ReconnectStateChanged?.Invoke();
            return changed;
        }

        public bool TryBindReconnect(string token, int clientId, out int playerId, out int previousClientId)
        {
            playerId = previousClientId = -1;
            if (string.IsNullOrEmpty(token) || token.Length != 64 || PlayerInfos == null)
                return false;
            for (int i = 0; i < PlayerInfos.Length; i++)
            {
                PlayerInfo player = PlayerInfos[i];
                if (player.IsBot || !_reconnectTokens.TryGetValue(player.PlayerId, out string expected) ||
                    !string.Equals(token, expected, StringComparison.Ordinal) ||
                    (!_disconnectedPlayers.Contains(player.PlayerId) && player.ControllerClientId != clientId))
                    continue;
                if (_reconnectingPlayers.TryGetValue(player.PlayerId, out int pendingClientId) && pendingClientId != clientId)
                    return false;
                playerId = player.PlayerId;
                previousClientId = player.ControllerClientId;
                player.ControllerClientId = clientId;
                PlayerInfos[i] = player;
                if (_disconnectedPlayers.Contains(player.PlayerId)) _reconnectingPlayers[player.PlayerId] = clientId;
                _loadedClientIds.Remove(previousClientId);
                return true;
            }
            return false;
        }

        public void CompleteReconnect(int playerId)
        {
            _disconnectedPlayers.Remove(playerId);
            _reconnectingPlayers.Remove(playerId);
            SetWaitingForReconnect(_disconnectedPlayers.Count > 0);
            ReconnectStateChanged?.Invoke();
        }

        public string GetReconnectWaitingNames()
        {
            var names = new List<string>();
            foreach (PlayerInfo player in PlayerInfos ?? Array.Empty<PlayerInfo>())
                if (_disconnectedPlayers.Contains(player.PlayerId)) names.Add(player.PlayerName);
            return string.Join(", ", names);
        }

        public void SetWaitingForReconnect(bool waiting)
        {
            if (waiting == IsWaitingForReconnect) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (waiting) _pauseStartedAt = now;
            else _pausedSeconds += now - _pauseStartedAt;
            IsWaitingForReconnect = waiting;
        }

        public void ResetReconnectState()
        {
            _reconnectTokens.Clear();
            _disconnectedPlayers.Clear();
            _reconnectingPlayers.Clear();
            _launchConnections.Clear();
            SetWaitingForReconnect(false);
            ReconnectStateChanged?.Invoke();
        }
    }
}
