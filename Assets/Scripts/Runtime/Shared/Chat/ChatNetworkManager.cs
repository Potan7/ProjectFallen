using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using R3;
using UnityEngine;
using VContainer;

namespace Runtime.Shared.Chat
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class ChatNetworkManager : NetworkBehaviour
    {
        public const int MaxChatMessageLength = 200;
        private const double ChatSendInterval = 0.5;
        private readonly Subject<(int SenderClientId, Color PlayerColor, string SenderName, string Message)> _messages = new();
        private readonly Dictionary<int, double> _nextChatTimes = new();
        private NetworkSession _networkSession;
        private double _nextLocalChatTime;

        public Observable<(int SenderClientId, Color PlayerColor, string SenderName, string Message)> OnChatMessageReceived => _messages;
        public bool CanSendChat => IsClientInitialized && Time.unscaledTimeAsDouble >= _nextLocalChatTime;

        [Inject]
        public void Initialize(NetworkSession networkSession) => _networkSession = networkSession;

        public override void OnStartServer()
        {
            base.OnStartServer();
            ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        }

        public override void OnStopServer()
        {
            ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
            _nextChatTimes.Clear();
            base.OnStopServer();
        }

        public override void OnStopClient()
        {
            _nextLocalChatTime = 0;
            base.OnStopClient();
        }

        private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped)
                _nextChatTimes.Remove(connection.ClientId);
        }

        public bool SendChatMessage(string message)
        {
            if (!CanSendChat || string.IsNullOrWhiteSpace(message) || message.Length > MaxChatMessageLength)
                return false;

            _nextLocalChatTime = Time.unscaledTimeAsDouble + ChatSendInterval;
            CmdSendChatMessage(message);
            return true;
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdSendChatMessage(string message, NetworkConnection caller = null)
        {
            if (caller == null || !caller.IsValid || !caller.IsActive ||
                string.IsNullOrWhiteSpace(message) || message.Length > MaxChatMessageLength)
                return;

            double now = Time.unscaledTimeAsDouble;
            if (_nextChatTimes.TryGetValue(caller.ClientId, out double nextTime) && now < nextTime)
                return;

            PlayerInfo[] players = _networkSession.PlayerInfos;
            if (players == null)
                return;

            // 로비와 게임이 공유하는 서버 명단에서 발신자의 닉네임과 색을 확정합니다.
            for (int i = 0; i < players.Length; i++)
            {
                PlayerInfo player = players[i];
                if (player.ControllerClientId != caller.ClientId)
                    continue;

                string name = string.IsNullOrWhiteSpace(player.PlayerName)
                    ? $"Player {caller.ClientId}" : player.PlayerName;
                string text = message.Replace('\r', ' ').Replace('\n', ' ').Trim();
                _nextChatTimes[caller.ClientId] = now + ChatSendInterval;
                RpcReceiveChatMessage(caller.ClientId, player.PlayerColor, name, text);
                return;
            }
        }

        [ObserversRpc]
        private void RpcReceiveChatMessage(int senderClientId, Color playerColor, string senderName, string message)
        {
            if (IsClientInitialized && !string.IsNullOrWhiteSpace(message))
                _messages.OnNext((senderClientId, playerColor, senderName, message));
        }

        private void OnDestroy() => _messages.Dispose();
    }
}
