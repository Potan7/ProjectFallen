using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Game.Presentation;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.GameFlow
{
    public sealed partial class DiceTurnService
    {
        private readonly IDiceService _diceService;
        private readonly IGameFlowService _gameFlowService;
        private readonly IPlayerMovementService _movementService;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly TurnFlowService _turnFlowService;
        private readonly TrapTriggerResolver _trapTriggerResolver;
        private bool _isResolvingRoll;

        public DiceTurnService(
            IDiceService diceService,
            IGameFlowService gameFlowService,
            IPlayerMovementService movementService,
            IMovementPresentationDispatcher movementDispatcher,
            TurnFlowService turnFlowService,
            TrapTriggerResolver trapTriggerResolver)
        {
            _diceService = diceService;
            _gameFlowService = gameFlowService;
            _movementService = movementService;
            _movementDispatcher = movementDispatcher;
            _turnFlowService = turnFlowService;
            _trapTriggerResolver = trapTriggerResolver;
        }

        public async UniTask HandleRollDiceAsync(
            int playerId,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            await ResolveRollAsync(
                playerId,
                null,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
        }

        private async UniTask ResolveRollAsync(
            int playerId,
            int? suppliedDiceResult,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (_isResolvingRoll || !_gameFlowService.IsPlayerTurn(playerId))
                return;

            _isResolvingRoll = true;
            try
            {
                int rawDiceResult =
                    suppliedDiceResult ?? _diceService.RollDice();
                var output = new GameplayResolutionOutput();
                var dicePayload = new DiceRolledTriggerPayload(playerId, rawDiceResult);
                await _trapTriggerResolver.ResolveAsync(dicePayload, output);

                int diceResult = dicePayload.CurrentValue;
                gameStateBroadcaster.SetLastDiceResult(diceResult);

                if (_movementService.TryMoveBy(
                        playerId,
                        diceResult,
                        MovementType.WalkAndJump,
                        out PlayerMovementData movementData))
                {
                    output.AddMovement(movementData);
                    UnityEngine.Debug.Log(
                        $"[DiceTurnService] Player {playerId} rolled {rawDiceResult}, resolved to {diceResult}. Moved {movementData.FromIndex} -> {movementData.ToIndex}");
                }

                await _trapTriggerResolver.ResolveMovementCheckpointsAsync(output);

                for (int i = 0; i < output.ArmedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapPlacement(output.ArmedTraps[i]);

                for (int i = 0; i < output.Movements.Count; i++)
                {
                    await _movementDispatcher.DispatchAsync(
                        output.Movements[i],
                        requiredClientCount,
                        movementBroadcaster);
                }

                // 모든 클라이언트의 이동 완료 응답 후 함정 표시를 갱신합니다.
                for (int i = 0; i < output.ConsumedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapRemoval(output.ConsumedTraps[i]);

                await _turnFlowService.AdvanceToNextTurnAsync();
            }
            finally
            {
                _isResolvingRoll = false;
            }
        }
    }
}
