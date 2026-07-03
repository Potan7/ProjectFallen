using Cysharp.Threading.Tasks;
using Runtime.Board;
using Runtime.Network;
using Runtime.Presentation;
using Runtime.Serialization;
using UnityEngine;

namespace Runtime.GameFlow
{
    public sealed class DiceTurnService
    {
        private readonly IDiceService _diceService;
        private readonly IBoardService _boardService;
        private readonly IGameFlowService _gameFlowService;
        private readonly NetworkPlayerRegistry _players;
        private readonly MovementPresentationCoordinator _presentationCoordinator;
        private readonly TurnFlowService _turnFlowService;

        public DiceTurnService(
            IDiceService diceService,
            IBoardService boardService,
            IGameFlowService gameFlowService,
            NetworkPlayerRegistry players,
            MovementPresentationCoordinator presentationCoordinator,
            TurnFlowService turnFlowService)
        {
            _diceService = diceService;
            _boardService = boardService;
            _gameFlowService = gameFlowService;
            _players = players;
            _presentationCoordinator = presentationCoordinator;
            _turnFlowService = turnFlowService;
        }

        public async UniTaskVoid HandleRollDiceAsync(
            int playerId,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_gameFlowService.IsPlayerTurn(playerId))
                return;

            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return;

            int diceResult = _diceService.RollDice();
            gameStateBroadcaster.SetLastDiceResult(diceResult);

            int currentPos = player.CurrentPosition.Value;
            int nextPos = _boardService.CalculateNextPosition(currentPos, diceResult);

            player.ServerSetPosition(nextPos);
            Debug.Log($"[DiceTurnService] Player {playerId} rolled {diceResult}. Moved {currentPos} -> {nextPos}");

            _presentationCoordinator.Reset();

            var movementData = new PlayerMovementData
            {
                PlayerId = playerId,
                FromIndex = currentPos,
                ToIndex = nextPos,
                MoveType = MovementType.WalkAndJump
            };

            movementBroadcaster.BroadcastMovementPresentation(movementData);
            await _presentationCoordinator.WaitForAllClientsAsync(requiredClientCount);

            await _turnFlowService.AdvanceToNextTurnAsync();
        }
    }
}
