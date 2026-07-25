using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Shared;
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
        private readonly NetworkSession _networkSession;
        private readonly GameLaunchCoordinator _launchCoordinator;

        private bool _gameStarted;

        public ServerGameSessionService(
            GameSessionSettings settings,
            NetworkPlayerRegistry playerRegistry,
            TurnFlowService turnFlowService,
            NetworkGameStateBridge stateBridge,
            ITrapRegistry trapRegistry,
            NetworkSession networkSession,
            GameLaunchCoordinator launchCoordinator)
        {
            _settings = settings;
            _playerRegistry = playerRegistry;
            _turnFlowService = turnFlowService;
            _stateBridge = stateBridge;
            _trapRegistry = trapRegistry;
            _networkSession = networkSession;
            _launchCoordinator = launchCoordinator;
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

            if (_launchCoordinator.LaunchState != GameLaunchState.WaitingForRegistry)
                return;

            PlayerInfo[] playerInfos = _networkSession.PlayerInfos;
            if (playerInfos == null || playerInfos.Length < _settings.MinimumPlayerCount)
            {
                _launchCoordinator.FailLaunch(
                    "[ServerGameSessionService] Frozen roster is missing or below the minimum player count.");
                return;
            }

            for (int i = 0; i < playerInfos.Length; i++)
            {
                if (_playerRegistry.TryGet(playerInfos[i].PlayerId, out _))
                    continue;

                UnityEngine.Debug.Log(
                    $"[ServerGameSessionService] Waiting for frozen roster. " +
                    $"{_playerRegistry.Count}/{playerInfos.Length}");
                return;
            }

            if (_playerRegistry.Count != playerInfos.Length)
            {
                _launchCoordinator.FailLaunch(
                    $"[ServerGameSessionService] Registry count {_playerRegistry.Count} does not match " +
                    $"frozen roster count {playerInfos.Length}.");
                return;
            }

            PlayerInfo[] orderedPlayerInfos = (PlayerInfo[])playerInfos.Clone();
            Array.Sort(
                orderedPlayerInfos,
                static (left, right) => left.PlayOrder.CompareTo(right.PlayOrder));

            var playerIds = new List<int>(orderedPlayerInfos.Length);
            for (int i = 0; i < orderedPlayerInfos.Length; i++)
            {
                if (i > 0 && orderedPlayerInfos[i - 1].PlayOrder == orderedPlayerInfos[i].PlayOrder)
                {
                    _launchCoordinator.FailLaunch(
                        $"[ServerGameSessionService] Duplicate play order: {orderedPlayerInfos[i].PlayOrder}.");
                    return;
                }

                playerIds.Add(orderedPlayerInfos[i].PlayerId);
            }

            if (!_launchCoordinator.TryCompleteRegistry())
                return;

            _gameStarted = true;
            _trapRegistry.Clear();

            _turnFlowService.StartGameAsync(playerIds).Forget();

            UnityEngine.Debug.Log($"[ServerGameSessionService] Game started with {playerIds.Count} players.");
        }
    }
}
