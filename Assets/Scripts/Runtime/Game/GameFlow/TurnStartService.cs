using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Game.Board;
using Runtime.Game.Presentation;
using Runtime.Game.Serialization;

namespace Runtime.Game.GameFlow
{
    /// <summary>
    /// 매 턴 시작 시 실행되는 서버 처리(Phase 효과 수명 갱신, '히히 못가' 스킵/후퇴 판정, 턴 카드 드래프트)를 총괄합니다.
    /// </summary>
    public class TurnStartService
    {
        private const int TurnDraftCandidateCount = 3;

        private readonly DraftService _draftService;
        private readonly NetworkPlayerRegistry _players;
        private readonly Phase2CardStateService _phase2State;
        private readonly MovementRangeEffectService _rangeEffects;
        private readonly IDiceService _diceService;
        private readonly IPlayerMovementService _movement;
        private readonly TrapTriggerResolver _trapResolver;
        private readonly CardFlowService _cardFlow;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly BoardSlotResolver _boardSlotResolver;
        private readonly VictoryService _victory;
        public TurnStartService(
            DraftService draftService,
            NetworkPlayerRegistry players,
            Phase2CardStateService phase2State,
            MovementRangeEffectService rangeEffects,
            IDiceService diceService,
            IPlayerMovementService movement,
            TrapTriggerResolver trapResolver,
            CardFlowService cardFlow,
            IMovementPresentationDispatcher movementDispatcher,
            BoardSlotResolver boardSlotResolver,
            VictoryService victory)
        {
            _draftService = draftService;
            _players = players;
            _phase2State = phase2State;
            _rangeEffects = rangeEffects;
            _diceService = diceService;
            _movement = movement;
            _trapResolver = trapResolver;
            _cardFlow = cardFlow;
            _movementDispatcher = movementDispatcher;
            _boardSlotResolver = boardSlotResolver;
            _victory = victory;
        }

        /// <summary>
        /// 턴 시작 이벤트를 처리합니다.
        /// 반환값이 true이면 턴이 스킵된 상태이므로 즉시 다음 턴으로 순환해야 함을 나타냅니다.
        /// </summary>
        public async UniTask<bool> HandleTurnStartedAsync(
            int playerId,
            INetworkGameStateBroadcaster gameBroadcaster = null,
            INetworkMovementBroadcaster movementBroadcaster = null)
        {
            _rangeEffects.ProcessTurnStarted(playerId);
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return false;

            if (await ResolveCantGoAsync(
                    playerId,
                    null,
                    gameBroadcaster,
                    movementBroadcaster))
                return true;

            string namespaceId = await _draftService.SelectCardAsync(
                playerId,
                CardPoolIds.TurnDraft,
                TurnDraftCandidateCount);
            if (!string.IsNullOrWhiteSpace(namespaceId))
                player.ServerAddCard(namespaceId);
            return false;
        }

        public UniTask<bool> HandleScenarioTurnStartedAsync(
            int playerId,
            int? forcedDiceSum,
            INetworkGameStateBroadcaster gameBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            _rangeEffects.ProcessTurnStarted(playerId);
            return ResolveCantGoAsync(
                playerId,
                forcedDiceSum,
                gameBroadcaster,
                movementBroadcaster);
        }

        private async UniTask<bool> ResolveCantGoAsync(
            int playerId,
            int? forcedDiceSum,
            INetworkGameStateBroadcaster gameBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            CantGoTurnResult result = _phase2State.ProcessTurnStart(
                playerId,
                out int targetPlayerId);
            if (result == CantGoTurnResult.None)
                return false;

            if (result == CantGoTurnResult.Skip)
            {
                gameBroadcaster?.BroadcastGameLog(
                    $"[히히 못가] P{playerId + 1}의 턴이 건너뛰어졌습니다.");
                return true;
            }

            var diceResults = new int[3];
            if (forcedDiceSum.HasValue)
            {
                // 시나리오에서 지정한 합계를 실제 1~6 눈 세 개로 분해합니다.
                int remaining = System.Math.Clamp(forcedDiceSum.Value, 3, 18);
                for (int i = 0; i < diceResults.Length; i++)
                {
                    int minimumForRest = diceResults.Length - i - 1;
                    diceResults[i] = System.Math.Min(6, remaining - minimumForRest);
                    remaining -= diceResults[i];
                }
            }
            else
            {
                for (int i = 0; i < diceResults.Length; i++)
                    diceResults[i] = _diceService.RollDice();
            }
            int diceSum = diceResults[0] + diceResults[1] + diceResults[2];
            if (gameBroadcaster != null)
                await gameBroadcaster.PlayDicePresentationAsync(diceResults, _players.Count);
            var output = new GameplayResolutionOutput();
            if (_movement.TryMoveBy(
                    targetPlayerId,
                    -diceSum,
                    MovementType.WalkAndJump,
                    out PlayerMovementData movement))
            {
                movement.TriggerBoardSlot = false;
                output.AddMovement(movement);
            }

            output.AddGameLog(
                $"[히히 못가] 주사위 3개 합 {diceSum}, " +
                $"P{targetPlayerId + 1}이(가) {diceSum}칸 후퇴합니다.");
            int requiredClientCount = _players.Count;
            await _trapResolver.ResolveMovementCheckpointsAsync(
                output,
                gameBroadcaster == null
                    ? null
                    : (trap, subjectPlayerId) => _cardFlow.ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameBroadcaster),
                movementBroadcaster == null
                    ? null
                    : value => _movementDispatcher.DispatchAsync(
                        value,
                        requiredClientCount,
                        movementBroadcaster),
                value => _boardSlotResolver.ResolveAsync(value, output, gameBroadcaster, requiredClientCount));
            await _trapResolver.ResolveDiscardCheckpointsAsync(
                output,
                gameBroadcaster == null
                    ? null
                    : (trap, subjectPlayerId) => _cardFlow.ServerConfirmTrapActivationAsync(
                        trap,
                        subjectPlayerId,
                        requiredClientCount,
                        gameBroadcaster));

            bool gameEnded = _victory.TryResolve(output, out int winnerPlayerId);
            for (int i = 0; i < output.ArmedTraps.Count; i++)
                gameBroadcaster?.BroadcastTrapPlacement(output.ArmedTraps[i]);
            for (int i = 0; i < output.ConsumedTraps.Count; i++)
                gameBroadcaster?.BroadcastTrapRemoval(output.ConsumedTraps[i]);
            for (int i = 0; i < output.GameLogs.Count; i++)
                gameBroadcaster?.BroadcastGameLog(output.GameLogs[i]);
            if (gameEnded)
                gameBroadcaster?.BroadcastVictory(winnerPlayerId);

            return false;
        }
    }
}
