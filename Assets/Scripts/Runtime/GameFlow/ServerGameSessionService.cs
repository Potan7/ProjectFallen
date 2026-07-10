using Cysharp.Threading.Tasks;
using Runtime.Network;
using UnityEngine;

namespace Runtime.GameFlow
{
    public sealed class ServerGameSessionService
    {
        private readonly GameSessionSettings _settings;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly TurnFlowService _turnFlowService;
        private readonly NetworkGameStateBridge _stateBridge;

        private bool _gameStarted;

        public ServerGameSessionService(
            GameSessionSettings settings,
            NetworkPlayerRegistry playerRegistry,
            TurnFlowService turnFlowService,
            NetworkGameStateBridge stateBridge)
        {
            _settings = settings;
            _playerRegistry = playerRegistry;
            _turnFlowService = turnFlowService;
            _stateBridge = stateBridge;
        }

        public void RegisterPlayer(NetworkPlayer player, System.Action<int, int, int, bool> onPositionChanged)
        {
            if (player == null)
                return;

            player.SetStateBridge(_stateBridge);
            _playerRegistry.Register(player, onPositionChanged);
            TryStartGame();
        }

        public void UnregisterPlayer(NetworkPlayer player)
        {
            _playerRegistry.Unregister(player);
        }

        public void TryStartGame()
        {
            if (_gameStarted)
                return;

            if (_playerRegistry.Count < _settings.MinimumPlayerCount)
            {
                Debug.Log($"[ServerGameSessionService] Waiting for more players. {_playerRegistry.Count}/{_settings.MinimumPlayerCount}");
                return;
            }

            _gameStarted = true;

            var playerIds = _playerRegistry.GetSortedPlayerIds();
            _turnFlowService.StartGameAsync(playerIds).Forget();

            Debug.Log($"[ServerGameSessionService] Game started with {playerIds.Count} players.");
        }
    }
}
