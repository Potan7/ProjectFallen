using System.Threading;
using Cysharp.Threading.Tasks;
using FishNet;
using FishNet.Connection;
using FishNet.Object;
using Runtime.Game.GameFlow;
using Runtime.Shared;
using UnityEngine;
using VContainer.Unity;

namespace Runtime.Game.Network
{
    public sealed class GamePlayerSpawnSettings
    {
        public GamePlayerSpawnSettings(NetworkObject playerPrefab)
        {
            PlayerPrefab = playerPrefab;
        }

        public NetworkObject PlayerPrefab { get; }
    }

    public sealed class GameServerBootstrap : IAsyncStartable
    {
        private readonly GameLaunchCoordinator _launchCoordinator;
        private readonly NetworkSession _networkSession;
        private readonly GamePlayerSpawnSettings _spawnSettings;
        private readonly PlayerControlRegistry _playerControlRegistry;
        private readonly ServerGameSessionService _sessionService;
        private readonly NetworkGameManager _networkGameManager;

        public GameServerBootstrap(
            GameLaunchCoordinator launchCoordinator,
            NetworkSession networkSession,
            GamePlayerSpawnSettings spawnSettings,
            PlayerControlRegistry playerControlRegistry,
            ServerGameSessionService sessionService,
            NetworkGameManager networkGameManager)
        {
            _launchCoordinator = launchCoordinator;
            _networkSession = networkSession;
            _spawnSettings = spawnSettings;
            _playerControlRegistry = playerControlRegistry;
            _sessionService = sessionService;
            _networkGameManager = networkGameManager;
        }

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            if (!InstanceFinder.IsServerStarted)
                return;

            // Wait until the launch coordinator is in a state where it can spawn players or has failed
            await UniTask.WaitUntil(
                _launchCoordinator,
                static coordinator =>
                    coordinator.LaunchState is GameLaunchState.SpawningPlayers or GameLaunchState.Failed,
                cancellationToken: cancellation);

            if (_launchCoordinator.LaunchState == GameLaunchState.Failed)
                return;

            SpawnPlayers();
        }

        private void SpawnPlayers()
        {
            if (_spawnSettings.PlayerPrefab == null)
            {
                _launchCoordinator.FailLaunch(
                    "[GameServerBootstrap] NetworkPlayer prefab is not configured.");
                return;
            }

            if (!_spawnSettings.PlayerPrefab.TryGetComponent(out NetworkPlayer _))
            {
                _launchCoordinator.FailLaunch(
                    "[GameServerBootstrap] Configured player prefab does not contain NetworkPlayer.");
                return;
            }

            if (!_launchCoordinator.GameScene.IsValid() ||
                !_launchCoordinator.GameScene.isLoaded)
            {
                _launchCoordinator.FailLaunch(
                    "[GameServerBootstrap] Game scene is not valid or loaded.");
                return;
            }

            PlayerInfo[] playerInfos = _networkSession.PlayerInfos;
            if (playerInfos == null || playerInfos.Length == 0)
            {
                _launchCoordinator.FailLaunch(
                    "[GameServerBootstrap] Frozen player roster is empty.");
                return;
            }

            var networkManager = InstanceFinder.NetworkManager;
            var serverManager = InstanceFinder.ServerManager;

            for (int i = 0; i < playerInfos.Length; i++)
            {
                PlayerInfo playerInfo = playerInfos[i];
                NetworkConnection connection = null;

                if (!playerInfo.IsBot && (!_playerControlRegistry.TryGetControllerClientId(
                        playerInfo.PlayerId,
                        out int controllerClientId) ||
                    !serverManager.Clients.TryGetValue(
                        controllerClientId,
                        out connection) ||
                    !connection.IsValid ||
                    !connection.IsActive))
                {
                    _launchCoordinator.FailLaunch(
                        $"[GameServerBootstrap] Player {playerInfo.PlayerId} controller connection is no longer valid.");
                    return;
                }

                NetworkObject playerObject = networkManager.GetPooledInstantiated(
                    _spawnSettings.PlayerPrefab,
                    Vector3.zero,
                    Quaternion.identity,
                    asServer: true);
                NetworkPlayer networkPlayer = playerObject.GetComponent<NetworkPlayer>();

                serverManager.Spawn(
                    playerObject,
                    connection,
                    _launchCoordinator.GameScene);

                networkPlayer.ServerInitialize(
                    playerInfo.PlayerId,
                    startPosition: 0, isBot: playerInfo.IsBot);
                networkPlayer.ServerBindGameManager(_networkGameManager);
                _networkGameManager.ServerRegisterPlayer(networkPlayer);

                Debug.Log(
                    $"[GameServerBootstrap] Spawned NetworkPlayer for player {playerInfo.PlayerId}.");
            }

            if (_launchCoordinator.TryCompletePlayerSpawning())
                _sessionService.TryStartGame();
        }
    }
}
