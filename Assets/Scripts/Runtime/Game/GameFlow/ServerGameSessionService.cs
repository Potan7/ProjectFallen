using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;
using UnityEngine;

namespace Runtime.Game.GameFlow
{
    public sealed class ServerGameSessionService
    {
        private readonly GameSessionSettings _settings;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly TurnFlowService _turnFlowService;
        private readonly NetworkGameStateBridge _stateBridge;
        private readonly ITrapRegistry _trapRegistry;

        private bool _gameStarted;

        public ServerGameSessionService(
            GameSessionSettings settings,
            NetworkPlayerRegistry playerRegistry,
            TurnFlowService turnFlowService,
            NetworkGameStateBridge stateBridge,
            ITrapRegistry trapRegistry)
        {
            _settings = settings;
            _playerRegistry = playerRegistry;
            _turnFlowService = turnFlowService;
            _stateBridge = stateBridge;
            _trapRegistry = trapRegistry;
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
                UnityEngine.Debug.Log($"[ServerGameSessionService] Waiting for more players. {_playerRegistry.Count}/{_settings.MinimumPlayerCount}");
                return;
            }

            _gameStarted = true;
            _trapRegistry.Clear();

            var playerIds = _playerRegistry.GetSortedPlayerIds();
            _turnFlowService.StartGameAsync(playerIds).Forget();

            UnityEngine.Debug.Log($"[ServerGameSessionService] Game started with {playerIds.Count} players.");
        }
    }
}
