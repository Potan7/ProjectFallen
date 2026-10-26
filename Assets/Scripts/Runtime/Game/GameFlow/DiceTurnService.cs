using Cysharp.Threading.Tasks;
using Runtime.Game.Board;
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
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly TurnFlowService _turnFlowService;
        private readonly TrapTriggerResolver _trapTriggerResolver;
        private readonly CardFlowService _cardFlowService;
        private readonly VictoryService _victoryService;
        private readonly BoardSlotResolver _boardSlotResolver;
        private readonly Phase2CardStateService _phase2State;
        private bool _isResolvingRoll;

        public DiceTurnService(
            IDiceService diceService,
            IGameFlowService gameFlowService,
            IPlayerMovementService movementService,
            NetworkPlayerRegistry playerRegistry,
            IMovementPresentationDispatcher movementDispatcher,
            TurnFlowService turnFlowService,
            TrapTriggerResolver trapTriggerResolver,
            CardFlowService cardFlowService,
            VictoryService victoryService,
            BoardSlotResolver boardSlotResolver,
            Phase2CardStateService phase2State)
        {
            _diceService = diceService;
            _gameFlowService = gameFlowService;
            _movementService = movementService;
            _playerRegistry = playerRegistry;
            _movementDispatcher = movementDispatcher;
            _turnFlowService = turnFlowService;
            _trapTriggerResolver = trapTriggerResolver;
            _cardFlowService = cardFlowService;
            _victoryService = victoryService;
            _boardSlotResolver = boardSlotResolver;
            _phase2State = phase2State;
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
                movementBroadcaster,
                advanceTurn: true);
        }

        private async UniTask ResolveRollAsync(
            int playerId,
            int? suppliedDiceResult,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster,
            bool advanceTurn,
            bool triggerBoardSlot = true)
        {
            if (_isResolvingRoll || !_gameFlowService.IsPlayerTurn(playerId))
                return;

            _isResolvingRoll = true;
            try
            {
                _turnFlowService.SetPhase(GameTurnPhase.Dice);
                int rawDiceResult =
                    suppliedDiceResult ?? _diceService.RollDice();

                // 원값을 먼저 보여준 뒤 함정이 결과를 바꾸도록 합니다.
                await gameStateBroadcaster.PlayDicePresentationAsync(
                    rawDiceResult,
                    requiredClientCount);

                var output = new GameplayResolutionOutput();
                var dicePayload = new DiceRolledTriggerPayload(playerId, rawDiceResult);
                await _trapTriggerResolver.ResolveAsync(
                    dicePayload,
                    output,
                    (trap, subjectPlayerId) => _cardFlowService.ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameStateBroadcaster));

                int diceResult = dicePayload.CurrentValue;
                int movementAmount = diceResult;
                if (_playerRegistry.TryGet(playerId, out NetworkPlayer player) &&
                    player.ServerConsumeReverseNextDiceMovement())
                {
                    movementAmount = -diceResult;
                }
                if (diceResult != rawDiceResult)
                    await gameStateBroadcaster.AdjustDicePresentationAsync(
                        diceResult,
                        requiredClientCount);

                gameStateBroadcaster.SetLastDiceResult(diceResult);
                _turnFlowService.SetPhase(GameTurnPhase.Movement);
                gameStateBroadcaster.BroadcastDiceRoll(
                    playerId,
                    rawDiceResult,
                    diceResult);

                var gambles = new System.Collections.Generic.List<GambleState>();
                _phase2State.CollectGamblesForRoll(playerId, gambles);
                for (int gambleIndex = 0; gambleIndex < gambles.Count; gambleIndex++)
                {
                    GambleState gamble = gambles[gambleIndex];
                    if (gamble.Prediction == diceResult)
                    {
                        System.Collections.Generic.List<int> playerIds =
                            _playerRegistry.GetSortedPlayerIds();
                        for (int i = 0; i < playerIds.Count; i++)
                        {
                            int affectedPlayerId = playerIds[i];
                            int amount = affectedPlayerId == gamble.OwnerPlayerId ? 5 : -5;
                            if (_movementService.TryMoveBy(
                                    affectedPlayerId,
                                    amount,
                                    MovementType.WalkAndJump,
                                    out PlayerMovementData gambleMovement))
                            {
                                gambleMovement.TriggerBoardSlot = false;
                                output.AddMovement(gambleMovement);
                            }
                        }

                        output.AddGameLog(
                            $"[일생일대의 도박] P{gamble.OwnerPlayerId + 1} 예측 적중 ({diceResult})");
                    }
                    else if (_playerRegistry.TryGet(
                                 gamble.OwnerPlayerId,
                                 out NetworkPlayer gambleOwner))
                    {
                        int discarded = gambleOwner.ServerDiscardRandomCards(3);
                        output.AddDiscardEvent(gamble.OwnerPlayerId, discarded);
                        output.AddGameLog(
                            $"[일생일대의 도박] P{gamble.OwnerPlayerId + 1} 예측 실패 " +
                            $"({gamble.Prediction} ≠ {diceResult}), 카드 {discarded}장 버림");
                    }
                }

                if (_movementService.TryMoveBy(
                        playerId,
                        movementAmount,
                        MovementType.WalkAndJump,
                        out PlayerMovementData movementData))
                {
                    movementData.TriggerBoardSlot = triggerBoardSlot;
                    output.AddMovement(movementData);
                    UnityEngine.Debug.Log(
                        $"[DiceTurnService] Player {playerId} rolled {rawDiceResult}, " +
                        $"resolved movement {movementAmount}. " +
                        $"Moved {movementData.FromIndex} -> {movementData.ToIndex}");
                }

                await _trapTriggerResolver.ResolveMovementCheckpointsAsync(
                    output,
                    (trap, subjectPlayerId) => _cardFlowService.ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameStateBroadcaster),
                    movement => _movementDispatcher.DispatchAsync(
                        movement,
                        requiredClientCount,
                        movementBroadcaster),
                    movement => _boardSlotResolver.ResolveAsync(movement, output, gameStateBroadcaster, requiredClientCount));

                await _trapTriggerResolver.ResolveDiscardCheckpointsAsync(
                    output,
                    (trap, subjectPlayerId) => _cardFlowService.ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameStateBroadcaster));

                // 서버 승리 상태는 연출 전에 잠가 추가 명령을 차단합니다.
                bool gameEnded = _victoryService.TryResolve(
                    output,
                    out int winnerPlayerId);

                for (int i = 0; i < output.ArmedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapPlacement(output.ArmedTraps[i]);

                // 모든 클라이언트의 이동 완료 응답 후 함정 표시를 갱신합니다.
                for (int i = 0; i < output.ConsumedTraps.Count; i++)
                    gameStateBroadcaster.BroadcastTrapRemoval(output.ConsumedTraps[i]);

                for (int i = 0; i < output.GameLogs.Count; i++)
                    gameStateBroadcaster.BroadcastGameLog(output.GameLogs[i]);

                if (gameEnded)
                {
                    gameStateBroadcaster.BroadcastVictory(winnerPlayerId);
                    return;
                }

                if (advanceTurn)
                {
                    await _turnFlowService.AdvanceToNextTurnAsync(
                        gameStateBroadcaster,
                        movementBroadcaster);
                }
            }
            finally
            {
                _isResolvingRoll = false;
            }
        }
    }
}
