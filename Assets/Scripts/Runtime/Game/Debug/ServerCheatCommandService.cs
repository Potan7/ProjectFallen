#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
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
        private static readonly TimeSpan ScenarioCardStepDelay =
            TimeSpan.FromSeconds(0.6d);

        private readonly IGameFlowService _gameFlowService;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly PlayerControlRegistry _playerControlRegistry;
        private readonly DiceTurnService _diceTurnService;
        private readonly DraftService _draftService;
        private readonly CardFlowService _cardFlowService;
        private readonly ICardDatabase _cardDatabase;
        private readonly ITrapRegistry _trapRegistry;
        private readonly IBoardService _boardService;
        private readonly IPlayerMovementService _playerMovementService;
        private readonly IMovementPresentationDispatcher _movementDispatcher;
        private readonly VictoryService _victoryService;
        private readonly Phase2CardStateService _phase2State;
        private readonly Phase3CardStateService _phase3State;
        private readonly MovementRangeEffectService _rangeEffects;
        private readonly Phase4CardStateService _phase4State;
        private readonly PlayerStatisticsService _statistics;
        private readonly TurnStartService _turnStartService;
        private readonly Phase5CardStateService _phase5State;

        public ServerCheatCommandService(
            IGameFlowService gameFlowService,
            NetworkPlayerRegistry playerRegistry,
            PlayerControlRegistry playerControlRegistry,
            DiceTurnService diceTurnService,
            DraftService draftService,
            CardFlowService cardFlowService,
            ICardDatabase cardDatabase,
            ITrapRegistry trapRegistry,
            IBoardService boardService,
            IPlayerMovementService playerMovementService,
            IMovementPresentationDispatcher movementDispatcher,
            VictoryService victoryService,
            Phase2CardStateService phase2State,
            Phase3CardStateService phase3State,
            MovementRangeEffectService rangeEffects,
            Phase4CardStateService phase4State,
            PlayerStatisticsService statistics,
            TurnStartService turnStartService,
            Phase5CardStateService phase5State)
        {
            _gameFlowService = gameFlowService;
            _playerRegistry = playerRegistry;
            _playerControlRegistry = playerControlRegistry;
            _diceTurnService = diceTurnService;
            _draftService = draftService;
            _cardFlowService = cardFlowService;
            _cardDatabase = cardDatabase;
            _trapRegistry = trapRegistry;
            _boardService = boardService;
            _playerMovementService = playerMovementService;
            _movementDispatcher = movementDispatcher;
            _victoryService = victoryService;
            _phase2State = phase2State;
            _phase3State = phase3State;
            _rangeEffects = rangeEffects;
            _phase4State = phase4State;
            _statistics = statistics;
            _turnStartService = turnStartService;
            _phase5State = phase5State;
        }

        public async UniTask<CardScenarioRunResult> HandleRunCardScenarioAsync(
            NetworkConnection caller,
            string scenarioName,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (caller is not { IsValid: true, IsLocalClient: true })
            {
                return CardScenarioRunResult.Fail(
                    "Only the local host can run card scenarios.");
            }

            if (!IsSafeScenarioName(scenarioName))
                return CardScenarioRunResult.Fail("Invalid scenario name.");

            TextAsset suiteAsset = Resources.Load<TextAsset>(
                $"CardScenarioSuites/{scenarioName}");
            if (suiteAsset != null)
            {
                CardScenarioSuiteDefinition suite;
                try
                {
                    suite = JsonUtility.FromJson<CardScenarioSuiteDefinition>(
                        suiteAsset.text);
                }
                catch (Exception exception)
                {
                    return CardScenarioRunResult.Fail(
                        $"Invalid scenario suite JSON: {exception.Message}");
                }

                if (suite?.scenarios == null || suite.scenarios.Length == 0)
                    return CardScenarioRunResult.Fail("Scenario suite is empty.");

                var suiteReports = new List<string>(suite.scenarios.Length);
                bool allSucceeded = true;
                for (int i = 0; i < suite.scenarios.Length; i++)
                {
                    string childName = suite.scenarios[i];
                    if (!IsSafeScenarioName(childName) ||
                        string.Equals(childName, scenarioName, StringComparison.Ordinal))
                    {
                        allSucceeded = false;
                        suiteReports.Add($"[{i + 1}] Invalid child scenario: {childName}");
                        continue;
                    }

                    CardScenarioRunResult child = await HandleRunCardScenarioAsync(
                        caller,
                        childName,
                        requiredClientCount,
                        gameStateBroadcaster,
                        movementBroadcaster);
                    allSucceeded &= child.Succeeded;
                    suiteReports.Add(child.Message);
                }

                string report =
                    $"=== Suite: {scenarioName} ===\n" +
                    string.Join("\n\n", suiteReports) +
                    $"\n\n{(allSucceeded ? "PASS" : "FAIL")}: " +
                    $"{suite.scenarios.Length}개 시나리오 실행";
                return allSucceeded
                    ? CardScenarioRunResult.Pass(report)
                    : CardScenarioRunResult.Fail(report);
            }

            TextAsset asset = Resources.Load<TextAsset>(
                $"CardScenarios/{scenarioName}");
            if (asset == null)
            {
                return CardScenarioRunResult.Fail(
                    $"Scenario not found: Resources/CardScenarios/{scenarioName}.json");
            }

            CardScenarioDefinition scenario;
            try
            {
                scenario = JsonUtility.FromJson<CardScenarioDefinition>(asset.text);
            }
            catch (Exception exception)
            {
                return CardScenarioRunResult.Fail(
                    $"Invalid scenario JSON: {exception.Message}");
            }

            if (!TryValidateScenario(scenario, out string validationError))
                return CardScenarioRunResult.Fail(validationError);

            if (_cardFlowService.IsCardUsePending)
                return CardScenarioRunResult.Fail("A card is already resolving.");

            var executionLog = new List<string>
            {
                $"시나리오 로드: {scenario.name}",
            };

            _draftService.ServerDebugCancelAll();
            _trapRegistry.Clear();
            _phase2State.Clear();
            _phase3State.Clear();
            _rangeEffects.Clear();
            _phase4State.Clear();
            _phase5State.Clear();
            _statistics.Clear();
            _cardFlowService.ServerResetActionCardLimit();
            gameStateBroadcaster.BroadcastActionCardLimitReached(false);
            if (gameStateBroadcaster is NetworkGameManager networkGameManager)
                networkGameManager.DebugBroadcastScenarioReset();
            executionLog.Add("기존 드래프트, 손패, 함정과 행동 카드 제한 초기화");

            List<int> registeredPlayerIds = _playerRegistry.GetSortedPlayerIds();
            for (int i = 0; i < registeredPlayerIds.Count; i++)
            {
                if (_playerRegistry.TryGet(
                        registeredPlayerIds[i],
                        out NetworkPlayer registeredPlayer))
                {
                    registeredPlayer.ServerDebugClearHand();
                }
            }

            for (int i = 0; i < scenario.players.Length; i++)
            {
                CardScenarioPlayer setup = scenario.players[i];
                _playerRegistry.TryGet(setup.playerId, out NetworkPlayer player);
                player.ServerSetPosition(setup.position);

                for (int cardIndex = 0; cardIndex < setup.hand.Length; cardIndex++)
                    player.ServerAddCard(setup.hand[cardIndex]);

                executionLog.Add(
                    $"P{setup.playerId} 설정: 위치 {setup.position}, " +
                    $"손패 [{string.Join(", ", setup.hand)}]");
            }

            // 이전 시나리오의 승리 상태도 지워 다음 검증이 독립적으로 시작되게 합니다.
            _gameFlowService.StartGame(registeredPlayerIds);
            if (!TrySetTurn(scenario.turnPlayerId))
            {
                return FailScenario(
                    scenario,
                    executionLog,
                    $"턴 플레이어를 P{scenario.turnPlayerId}로 설정하지 못함");
            }
            executionLog.Add($"현재 턴 설정: P{scenario.turnPlayerId}");

            for (int i = 0; i < scenario.actions.Length; i++)
            {
                CardScenarioAction action = scenario.actions[i];
                bool succeeded;
                if (string.Equals(action.type, "useCard", StringComparison.Ordinal))
                {
                    succeeded = await ExecuteUseCardAsync(
                        action,
                        i,
                        executionLog,
                        requiredClientCount,
                        gameStateBroadcaster,
                        movementBroadcaster);
                }
                else if (string.Equals(action.type, "roll", StringComparison.Ordinal))
                {
                    succeeded = await ExecuteRollAsync(
                        action,
                        i,
                        executionLog,
                        requiredClientCount,
                        gameStateBroadcaster,
                        movementBroadcaster);
                }
                else if (string.Equals(action.type, "draft", StringComparison.Ordinal))
                {
                    succeeded = await ExecuteDraftAsync(action, i, executionLog);
                }
                else if (string.Equals(
                             action.type,
                             "recordNeutralizedTrap",
                             StringComparison.Ordinal))
                {
                    succeeded = ExecuteRecordNeutralizedTrap(action, i, executionLog);
                }
                else if (string.Equals(action.type, "nextTurn", StringComparison.Ordinal))
                {
                    succeeded = await ExecuteNextTurnAsync(
                        action,
                        i,
                        executionLog,
                        gameStateBroadcaster,
                        movementBroadcaster);
                }
                else if (string.Equals(action.type, "emote", StringComparison.Ordinal))
                {
                    succeeded = ExecuteEmote(action, i, executionLog);
                }
                else if (string.Equals(action.type, "pause", StringComparison.Ordinal))
                {
                    succeeded = gameStateBroadcaster is NetworkGameManager manager &&
                                _playerRegistry.TryGet(
                                    action.playerId,
                                    out NetworkPlayer pausePlayer) &&
                                manager.ServerTriggerToiletGhost(pausePlayer.Owner);
                    if (succeeded)
                        executionLog.Add($"액션 {i + 1}: 메뉴 열기 -> 화장실 귀신 발동");
                }
                else
                    succeeded = false;

                if (!succeeded)
                {
                    return FailScenario(
                        scenario,
                        executionLog,
                        $"액션 {i + 1} 실패 ({action.type})");
                }
            }

            return VerifyScenario(scenario, executionLog);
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

        private async UniTask<bool> ExecuteUseCardAsync(
            CardScenarioAction action,
            int actionIndex,
            List<string> executionLog,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_gameFlowService.IsPlayerTurn(action.playerId) ||
                !_playerRegistry.TryGet(action.playerId, out NetworkPlayer player) ||
                !player.ServerTryGetHandCard(action.card, out HandCard handCard) ||
                !_cardDatabase.TryGetCardData(action.card, out CardData card))
            {
                return false;
            }

            if (!TryCreateSelection(
                    action.playerId,
                    action.selection,
                    card,
                    out CardUseSelection selection))
            {
                return false;
            }

            executionLog.Add(
                $"액션 {actionIndex + 1}: P{action.playerId}가 " +
                    $"{action.card} 사용 -> {FormatSelection(selection, card)}");

            if (action.choice >= 0)
                _phase4State.DebugQueueChoice(action.playerId, action.choice);
            if (action.targetChoice >= 0)
                _phase4State.DebugQueueChoice(selection.PlayerId, action.targetChoice);

            UniTask<bool> useTask = _cardFlowService.ServerTryUseCardAsync(
                player,
                handCard.InstanceId,
                selection,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);

            // 카드 발표와 대응 연출을 눈으로 확인할 최소 시간을 보장합니다.
            await UniTask.Delay(ScenarioCardStepDelay, ignoreTimeScale: true);

            CardScenarioCounter[] counters =
                action.counters ?? Array.Empty<CardScenarioCounter>();
            for (int i = 0; i < counters.Length; i++)
            {
                CardScenarioCounter counter = counters[i];
                if (_cardFlowService.DebugPendingCardPlayId <= 0 ||
                    !_playerRegistry.TryGet(
                        counter.playerId,
                        out NetworkPlayer responder) ||
                    !responder.ServerTryGetHandCard(
                        counter.card,
                        out HandCard counterHandCard) ||
                    !_cardDatabase.TryGetCardData(
                        counter.card,
                        out CardData counterCard) ||
                    !TryCreateSelection(
                        counter.playerId,
                        counter.selection,
                        counterCard,
                        out CardUseSelection counterSelection) ||
                    !_cardFlowService.ServerTryUseCounterCard(
                        responder,
                        counterHandCard.InstanceId,
                        _cardFlowService.DebugPendingCardPlayId,
                        _cardFlowService.DebugPendingEntryId,
                        counterSelection,
                        gameStateBroadcaster))
                {
                    PassCurrentResponseWindow();
                    await useTask;
                    return false;
                }

                executionLog.Add(
                    $"액션 {actionIndex + 1}.{i + 1}: P{counter.playerId}가 " +
                    $"{counter.card}로 대응 -> {FormatSelection(counterSelection, counterCard)}");
                await UniTask.Delay(ScenarioCardStepDelay, ignoreTimeScale: true);
            }

            PassCurrentResponseWindow();
            bool succeeded = await useTask;
            executionLog.Add(
                $"액션 {actionIndex + 1} 카드 해결: " +
                (succeeded ? "성공" : "실패"));
            return succeeded;
        }

        private async UniTask<bool> ExecuteRollAsync(
            CardScenarioAction action,
            int actionIndex,
            List<string> executionLog,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_gameFlowService.IsPlayerTurn(action.playerId) ||
                !_playerRegistry.TryGet(action.playerId, out NetworkPlayer player) ||
                action.dice is < 1 or > 6)
            {
                return false;
            }

            int startPosition = player.CurrentPosition.Value;
            if (action.choice >= 0)
                _phase4State.DebugQueueChoice(action.playerId, action.choice);
            if (action.miniGameDice >= 0)
                _phase4State.DebugQueueDice(action.miniGameDice);

            await _diceTurnService.HandleScenarioRollDiceAsync(
                action.playerId,
                action.dice,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
            int endPosition = player.CurrentPosition.Value;
            string direction = endPosition < startPosition
                ? "후퇴"
                : endPosition > startPosition
                    ? "전진"
                    : "제자리";
            executionLog.Add(
                $"액션 {actionIndex + 1}: P{action.playerId} 주사위 {action.dice}, " +
                $"위치 {startPosition} -> {endPosition} ({direction})");
            return true;
        }

        private async UniTask<bool> ExecuteDraftAsync(
            CardScenarioAction action,
            int actionIndex,
            List<string> executionLog)
        {
            if (!_playerRegistry.TryGet(action.playerId, out NetworkPlayer player) ||
                !player.ServerHasAutoDraftPick())
            {
                return false;
            }

            string picked = await _draftService.SelectCardAsync(
                action.playerId,
                CardPoolIds.TurnDraft,
                candidateCount: 3);
            if (string.IsNullOrWhiteSpace(picked))
                return false;

            player.ServerAddCard(picked);
            executionLog.Add(
                $"액션 {actionIndex + 1}: P{action.playerId} 자동 드래프트 완료 " +
                $"(손패 {player.HandCount.Value}장)");
            return true;
        }

        private async UniTask<bool> ExecuteNextTurnAsync(
            CardScenarioAction action,
            int actionIndex,
            List<string> executionLog,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            _gameFlowService.MoveToNextTurn();
            _cardFlowService.ServerResetActionCardLimit();

            for (int i = 0; i < 32; i++)
            {
                int playerId = _gameFlowService.CurrentTurnPlayerId.CurrentValue;
                bool skipped = await _turnStartService.HandleScenarioTurnStartedAsync(
                    playerId,
                    action.dice > 0 ? action.dice : null,
                    gameStateBroadcaster,
                    movementBroadcaster);
                if (!skipped)
                {
                    executionLog.Add(
                        $"액션 {actionIndex + 1}: 다음 턴 -> P{playerId}");
                    return true;
                }

                executionLog.Add(
                    $"액션 {actionIndex + 1}: P{playerId} 턴 스킵");
                _gameFlowService.MoveToNextTurn();
                _cardFlowService.ServerResetActionCardLimit();
            }

            return false;
        }

        private bool ExecuteRecordNeutralizedTrap(
            CardScenarioAction action,
            int actionIndex,
            List<string> executionLog)
        {
            int neutralizerPlayerId = action.selection?.playerId ?? -1;
            if (neutralizerPlayerId < 0 ||
                !_cardDatabase.TryGetCardData(action.card, out CardData card) ||
                card.cardType != CardType.Trap)
            {
                return false;
            }

            _trapRegistry.RecordNeutralized(
                action.playerId,
                card,
                neutralizerPlayerId);
            executionLog.Add(
                $"액션 {actionIndex + 1}: P{action.playerId}의 {action.card}이(가) " +
                $"P{neutralizerPlayerId}에게 무효화된 이력 설정");
            return true;
        }

        private bool ExecuteEmote(
            CardScenarioAction action,
            int actionIndex,
            List<string> executionLog)
        {
            if (!_playerRegistry.TryGet(action.playerId, out _))
                return false;

            int count = Mathf.Max(1, action.count);
            _statistics.Increment(action.playerId, PlayerStatistic.EmotesUsed, count);
            executionLog.Add(
                $"액션 {actionIndex + 1}: P{action.playerId} 감정표현 {count}회 누적");
            return true;
        }

        private void PassCurrentResponseWindow()
        {
            int cardPlayId = _cardFlowService.DebugPendingCardPlayId;
            int entryId = _cardFlowService.DebugPendingEntryId;
            if (cardPlayId <= 0 || entryId <= 0)
                return;

            List<int> playerIds = _playerRegistry.GetSortedPlayerIds();
            for (int i = 0; i < playerIds.Count; i++)
            {
                if (_playerRegistry.TryGet(playerIds[i], out NetworkPlayer player) &&
                    player.Owner.IsValid)
                {
                    _cardFlowService.ServerRegisterNoResponse(
                        cardPlayId,
                        entryId,
                        player.Owner.ClientId);
                }
            }
        }

        private bool TrySetTurn(int playerId)
        {
            for (int i = 0; i <= _playerRegistry.Count; i++)
            {
                if (_gameFlowService.CurrentTurnPlayerId.CurrentValue == playerId)
                {
                    _cardFlowService.ServerResetActionCardLimit();
                    return true;
                }

                _gameFlowService.MoveToNextTurn();
            }

            return false;
        }

        private bool TryValidateScenario(
            CardScenarioDefinition scenario,
            out string error)
        {
            if (scenario == null ||
                scenario.players == null ||
                scenario.players.Length == 0 ||
                scenario.actions == null ||
                scenario.expect == null)
            {
                error = "Scenario requires players, actions, and expect.";
                return false;
            }

            var configuredPlayerIds = new HashSet<int>();
            if (scenario.players.Length != _playerRegistry.Count)
            {
                error = $"Scenario requires exactly {scenario.players.Length} registered players.";
                return false;
            }

            for (int i = 0; i < scenario.players.Length; i++)
            {
                CardScenarioPlayer player = scenario.players[i];
                if (!configuredPlayerIds.Add(player.playerId) ||
                    !_playerRegistry.TryGet(player.playerId, out _) ||
                    player.position < 0 ||
                    player.position >= _boardService.TrackLength ||
                    player.hand == null)
                {
                    error = $"Invalid player setup at index {i}.";
                    return false;
                }

                for (int cardIndex = 0; cardIndex < player.hand.Length; cardIndex++)
                {
                    if (!_cardDatabase.TryGetCardData(player.hand[cardIndex], out _))
                    {
                        error = $"Unknown card: {player.hand[cardIndex]}.";
                        return false;
                    }
                }
            }

            if (!configuredPlayerIds.Contains(scenario.turnPlayerId))
            {
                error = $"Turn player {scenario.turnPlayerId} is not configured.";
                return false;
            }

            for (int i = 0; i < scenario.actions.Length; i++)
            {
                CardScenarioAction action = scenario.actions[i];
                bool knownType =
                    string.Equals(action.type, "useCard", StringComparison.Ordinal) ||
                    string.Equals(action.type, "roll", StringComparison.Ordinal) ||
                    string.Equals(action.type, "draft", StringComparison.Ordinal) ||
                    string.Equals(action.type, "recordNeutralizedTrap", StringComparison.Ordinal) ||
                    string.Equals(action.type, "nextTurn", StringComparison.Ordinal) ||
                    string.Equals(action.type, "emote", StringComparison.Ordinal) ||
                    string.Equals(action.type, "pause", StringComparison.Ordinal);
                if (!knownType)
                {
                    error = $"Unknown action type at index {i}: {action.type}.";
                    return false;
                }

                if (string.Equals(action.type, "useCard", StringComparison.Ordinal) &&
                    !_cardDatabase.TryGetCardData(action.card, out _))
                {
                    error = $"Unknown action card: {action.card}.";
                    return false;
                }

                CardScenarioCounter[] counters =
                    action.counters ?? Array.Empty<CardScenarioCounter>();
                for (int counterIndex = 0; counterIndex < counters.Length; counterIndex++)
                {
                    if (!_cardDatabase.TryGetCardData(
                            counters[counterIndex].card,
                            out CardData counterCard) ||
                        counterCard.cardType != CardType.Counter)
                    {
                        error = $"Invalid counter at action {i}, index {counterIndex}.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        private CardScenarioRunResult VerifyScenario(
            CardScenarioDefinition scenario,
            List<string> executionLog)
        {
            var failures = new List<string>();
            if (_gameFlowService.CurrentTurnPlayerId.CurrentValue !=
                scenario.expect.turnPlayerId)
            {
                failures.Add(
                    $"turn expected {scenario.expect.turnPlayerId}, " +
                    $"actual {_gameFlowService.CurrentTurnPlayerId.CurrentValue}");
            }

            if (_gameFlowService.WinnerPlayerId != scenario.expect.winnerPlayerId)
            {
                failures.Add(
                    $"winner expected {scenario.expect.winnerPlayerId}, " +
                    $"actual {_gameFlowService.WinnerPlayerId}");
            }

            if (scenario.expect.activePopstarCount >= 0 &&
                _rangeEffects.CountSource("core:popstar") != scenario.expect.activePopstarCount)
            {
                failures.Add(
                    $"active popstar expected {scenario.expect.activePopstarCount}, " +
                    $"actual {_rangeEffects.CountSource("core:popstar")}");
            }

            if (scenario.expect.toiletGhostTriggerCount >= 0 &&
                _phase3State.ToiletGhostTriggerCount !=
                scenario.expect.toiletGhostTriggerCount)
            {
                failures.Add(
                    $"toilet ghost triggers expected " +
                    $"{scenario.expect.toiletGhostTriggerCount}, actual " +
                    $"{_phase3State.ToiletGhostTriggerCount}");
            }

            if (scenario.expect.activeEvenTileCount >= 0 &&
                _phase4State.ActiveEvenTileCount != scenario.expect.activeEvenTileCount)
            {
                failures.Add(
                    $"active even tiles expected {scenario.expect.activeEvenTileCount}, " +
                    $"actual {_phase4State.ActiveEvenTileCount}");
            }

            if (scenario.expect.totalHandCount >= 0)
            {
                int total = 0;
                foreach (int playerId in _playerRegistry.GetSortedPlayerIds())
                    if (_playerRegistry.TryGet(playerId, out NetworkPlayer player)) total += player.HandCount.Value;
                executionLog.Add($"검증 전체 손패: {total}/{scenario.expect.totalHandCount}");
                if (total != scenario.expect.totalHandCount)
                    failures.Add($"total hand count expected {scenario.expect.totalHandCount}, actual {total}");
            }

            CardScenarioExpectedPlayer[] players =
                scenario.expect.players ?? Array.Empty<CardScenarioExpectedPlayer>();
            for (int i = 0; i < players.Length; i++)
            {
                CardScenarioExpectedPlayer expected = players[i];
                if (!_playerRegistry.TryGet(expected.playerId, out NetworkPlayer player))
                {
                    failures.Add($"player {expected.playerId} is missing");
                    continue;
                }

                executionLog.Add(
                    $"검증 P{expected.playerId}: 위치 " +
                    $"{player.CurrentPosition.Value}/{expected.position}, 손패 " +
                    $"{player.HandCount.Value}/{expected.handCount}");

                if (player.CurrentPosition.Value != expected.position)
                {
                    failures.Add(
                        $"player {expected.playerId} position expected " +
                        $"{expected.position}, actual {player.CurrentPosition.Value}");
                }

                if (player.HandCount.Value != expected.handCount)
                {
                    failures.Add(
                        $"player {expected.playerId} hand count expected " +
                        $"{expected.handCount}, actual {player.HandCount.Value}");
                }

                VerifyCards(expected.playerId, player, expected.hasCards, true, failures);
                VerifyCards(expected.playerId, player, expected.missingCards, false, failures);
            }

            if (failures.Count > 0)
            {
                return FailScenario(
                    scenario,
                    executionLog,
                    "검증 실패:\n- " + string.Join("\n- ", failures));
            }

            return CardScenarioRunResult.Pass(
                BuildScenarioReport(
                    scenario,
                    executionLog,
                    $"PASS ({scenario.actions.Length}개 액션)"));
        }

        private static CardScenarioRunResult FailScenario(
            CardScenarioDefinition scenario,
            List<string> executionLog,
            string reason)
        {
            return CardScenarioRunResult.Fail(
                BuildScenarioReport(scenario, executionLog, $"FAIL: {reason}"));
        }

        private static string BuildScenarioReport(
            CardScenarioDefinition scenario,
            List<string> executionLog,
            string result)
        {
            var lines = new List<string>(executionLog.Count + 2)
            {
                $"=== {scenario.name} ===",
            };
            for (int i = 0; i < executionLog.Count; i++)
                lines.Add($"{i + 1}. {executionLog[i]}");
            lines.Add(result);
            return string.Join("\n", lines);
        }

        private static string FormatSelection(
            in CardUseSelection selection,
            CardData card)
        {
            if (card?.targetSelector?.SelectionMode ==
                CardTargetSelector.CardTargetSelectionMode.SelectNumber)
            {
                return $"예측 {selection.TileIndex}";
            }

            return selection.TileIndex >= 0
                ? $"P{selection.PlayerId} 타일 {selection.TileIndex}"
                : $"P{selection.PlayerId}";
        }

        private static void VerifyCards(
            int playerId,
            NetworkPlayer player,
            string[] cards,
            bool expectedPresent,
            List<string> failures)
        {
            if (cards == null)
                return;

            for (int i = 0; i < cards.Length; i++)
            {
                bool present = player.ServerHasCard(cards[i]);
                if (present != expectedPresent)
                {
                    failures.Add(
                        $"player {playerId} card {cards[i]} expected " +
                        (expectedPresent ? "present" : "missing"));
                }
            }
        }

        private static bool TryCreateSelection(
            int ownerPlayerId,
            CardScenarioSelection configured,
            CardData card,
            out CardUseSelection selection)
        {
            CardTargetSelector.CardTargetSelectionMode mode =
                card.targetSelector?.SelectionMode ??
                CardTargetSelector.CardTargetSelectionMode.Self;
            if (mode == CardTargetSelector.CardTargetSelectionMode.Self)
            {
                selection = new CardUseSelection(ownerPlayerId);
                return true;
            }

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectNumber)
            {
                int number = configured?.number ?? 0;
                selection = new CardUseSelection(ownerPlayerId, number);
                return number is >= 1 and <= 6;
            }

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectDirection)
            {
                int direction = configured?.number ?? 0;
                selection = new CardUseSelection(ownerPlayerId, direction);
                return direction is -1 or 1;
            }

            if (configured == null || configured.playerId < 0)
            {
                selection = CardUseSelection.Invalid;
                return false;
            }

            selection = mode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile
                ? new CardUseSelection(configured.playerId, configured.tileIndex)
                : new CardUseSelection(configured.playerId);
            return mode != CardTargetSelector.CardTargetSelectionMode.SelectBoardTile ||
                   configured.tileIndex >= 0;
        }

        private static bool IsSafeScenarioName(string scenarioName)
        {
            if (string.IsNullOrWhiteSpace(scenarioName))
                return false;

            for (int i = 0; i < scenarioName.Length; i++)
            {
                char character = scenarioName[i];
                if (!char.IsLetterOrDigit(character) &&
                    character != '_' &&
                    character != '-')
                {
                    return false;
                }
            }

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

    public readonly struct CardScenarioRunResult
    {
        public readonly bool Succeeded;
        public readonly string Message;

        private CardScenarioRunResult(bool succeeded, string message)
        {
            Succeeded = succeeded;
            Message = message;
        }

        public static CardScenarioRunResult Pass(string message) => new(true, message);
        public static CardScenarioRunResult Fail(string message) => new(false, message);
    }

    [Serializable]
    internal sealed class CardScenarioDefinition
    {
        public string name;
        public int turnPlayerId;
        public CardScenarioPlayer[] players;
        public CardScenarioAction[] actions;
        public CardScenarioExpectation expect;
    }

    [Serializable]
    internal sealed class CardScenarioSuiteDefinition
    {
        public string[] scenarios;
    }

    [Serializable]
    internal sealed class CardScenarioPlayer
    {
        public int playerId;
        public int position;
        public string[] hand;
    }

    [Serializable]
    internal sealed class CardScenarioAction
    {
        public string type;
        public int playerId;
        public string card;
        public int dice;
        public int count;
        public int choice = -1;
        public int targetChoice = -1;
        public int miniGameDice = -1;
        public CardScenarioSelection selection;
        public CardScenarioCounter[] counters;
    }

    [Serializable]
    internal sealed class CardScenarioCounter
    {
        public int playerId;
        public string card;
        public CardScenarioSelection selection;
    }

    [Serializable]
    internal sealed class CardScenarioSelection
    {
        public int playerId;
        public int tileIndex;
        public int number;
    }

    [Serializable]
    internal sealed class CardScenarioExpectation
    {
        public int turnPlayerId;
        public int winnerPlayerId;
        public CardScenarioExpectedPlayer[] players;
        public int activePopstarCount = -1;
        public int toiletGhostTriggerCount = -1;
        public int activeEvenTileCount = -1;
        public int totalHandCount = -1;
    }

    [Serializable]
    internal sealed class CardScenarioExpectedPlayer
    {
        public int playerId;
        public int position;
        public int handCount;
        public string[] hasCards;
        public string[] missingCards;
    }
}
#endif
