#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Presentation;
using Runtime.Game.Serialization;
using Runtime.Shared;
using UnityEngine;

namespace Runtime.Game.Debugging
{
    public sealed class ServerCheatCommandService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly PlayerControlRegistry _playerControlRegistry;
        private readonly DiceTurnService _diceTurnService;
        private readonly ICardDatabase _cardDatabase;
        private readonly IBoardService _boardService;
        private readonly IPlayerMovementService _playerMovementService;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly VictoryService _victoryService;

        public ServerCheatCommandService(
            IGameFlowService gameFlowService,
            NetworkPlayerRegistry playerRegistry,
            PlayerControlRegistry playerControlRegistry,
            DiceTurnService diceTurnService,
            ICardDatabase cardDatabase,
            IBoardService boardService,
            IPlayerMovementService playerMovementService,
            IMovementPresentationDispatcher movementDispatcher,
            VictoryService victoryService)
        {
            _gameFlowService = gameFlowService;
            _playerRegistry = playerRegistry;
            _playerControlRegistry = playerControlRegistry;
            _diceTurnService = diceTurnService;
            _cardDatabase = cardDatabase;
            _boardService = boardService;
            _playerMovementService = playerMovementService;
            _movementDispatcher = movementDispatcher;
            _victoryService = victoryService;
        }

        public UniTask HandleForcedRollAsync(
            NetworkConnection caller,
            int playerId,
            int forcedDiceResult,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!TryGetControlledTurnPlayer(caller, playerId, out _))
                return UniTask.CompletedTask;

            return _diceTurnService.HandleForcedRollDiceAsync(
                playerId,
                forcedDiceResult,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
        }

        public bool HandleGiveCard(
            NetworkConnection caller,
            int playerId,
            ulong networkCardId)
        {
            if (!TryGetControlledPlayer(caller, playerId, out NetworkPlayer player))
                return false;

            if (!_cardDatabase.TryGetNamespaceId(
                    networkCardId,
                    out string namespaceId) ||
                !_cardDatabase.TryGetCardData(namespaceId, out _))
            {
                Debug.LogWarning(
                    $"[ServerCheatCommandService] Network card ID does not exist: " +
                    $"{networkCardId:X16}.");
                return false;
            }

            // 실제 핸드 변경과 소유 클라이언트 동기화는 기존 서버 기능을 재사용한다.
            player.ServerAddCard(namespaceId);
            return true;
        }

        public async UniTask<bool> HandleMoveAsync(
            NetworkConnection caller,
            int playerId,
            int destination,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!TryGetControlledPlayer(caller, playerId, out _))
                return false;

            if (destination < 0 || destination >= _boardService.TrackLength)
            {
                Debug.LogWarning(
                    $"[ServerCheatCommandService] Destination is outside the board: {destination}.");
                return false;
            }

            if (!_playerMovementService.TryMoveTo(
                    playerId,
                    destination,
                    MovementType.Teleport,
                    out PlayerMovementData movement))
            {
                return false;
            }

            var resolution = new GameplayResolutionOutput();
            resolution.AddMovement(movement);

            // 치트 이동도 일반 이동과 같은 서버 승리 판정을 거친다.
            bool gameEnded = _victoryService.TryResolve(resolution, out int winnerPlayerId);

            await _movementDispatcher.DispatchAsync(
                movement,
                requiredClientCount,
                movementBroadcaster);

            if (gameEnded)
                gameStateBroadcaster.BroadcastVictory(winnerPlayerId);

            return true;
        }

        private bool TryGetControlledTurnPlayer(
            NetworkConnection caller,
            int playerId,
            out NetworkPlayer player)
        {
            player = null;
            return _gameFlowService.CurrentTurnPlayerId.CurrentValue == playerId &&
                   TryGetControlledPlayer(caller, playerId, out player);
        }

        private bool TryGetControlledPlayer(
            NetworkConnection caller,
            int playerId,
            out NetworkPlayer player)
        {
            player = null;

            // 개발 명령도 다른 Connection이 소유한 플레이어는 조작할 수 없다.
            return _playerControlRegistry.CanControl(caller, playerId) &&
                   _playerRegistry.TryGet(playerId, out player);
        }
    }
}
#endif
