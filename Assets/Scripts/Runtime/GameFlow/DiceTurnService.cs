using Cysharp.Threading.Tasks;
using Runtime.Network;
using Runtime.Presentation;
using Runtime.Serialization;
using UnityEngine;

namespace Runtime.GameFlow
{
    public sealed class DiceTurnService
    {
        private readonly IDiceService _diceService;
        private readonly IGameFlowService _gameFlowService;
        private readonly IPlayerMovementService _movementService;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly TurnFlowService _turnFlowService;

        public DiceTurnService(
            IDiceService diceService,
            IGameFlowService gameFlowService,
            IPlayerMovementService movementService,
            IMovementPresentationDispatcher movementDispatcher,
            TurnFlowService turnFlowService)
        {
            _diceService = diceService;
            _gameFlowService = gameFlowService;
            _movementService = movementService;
            _movementDispatcher = movementDispatcher;
            _turnFlowService = turnFlowService;
        }

        public async UniTask HandleRollDiceAsync(
            int playerId,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_gameFlowService.IsPlayerTurn(playerId))
                return;

            int diceResult = _diceService.RollDice();
            gameStateBroadcaster.SetLastDiceResult(diceResult);

            if (_movementService.TryMoveBy(
                    playerId,
                    diceResult,
                    MovementType.WalkAndJump,
                    out PlayerMovementData movementData))
            {
                Debug.Log(
                    $"[DiceTurnService] Player {playerId} rolled {diceResult}. Moved {movementData.FromIndex} -> {movementData.ToIndex}");
                await _movementDispatcher.DispatchAsync(
                    movementData,
                    requiredClientCount,
                    movementBroadcaster);
            }

            await _turnFlowService.AdvanceToNextTurnAsync();
        }
    }
}
