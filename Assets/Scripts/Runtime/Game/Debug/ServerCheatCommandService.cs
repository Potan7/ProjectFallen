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
            VictoryService victoryService)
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

            _draftService.ServerDebugCancelAll();
            _trapRegistry.Clear();
            _cardFlowService.ServerResetActionCardLimit();
            gameStateBroadcaster.BroadcastActionCardLimitReached(false);
            if (gameStateBroadcaster is NetworkGameManager networkGameManager)
                networkGameManager.DebugBroadcastScenarioReset();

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
            }

            if (!TrySetTurn(scenario.turnPlayerId))
            {
                return CardScenarioRunResult.Fail(
                    $"Could not set turn player to {scenario.turnPlayerId}.");
            }

            for (int i = 0; i < scenario.actions.Length; i++)
            {
                CardScenarioAction action = scenario.actions[i];
                bool succeeded;
                if (string.Equals(action.type, "useCard", StringComparison.Ordinal))
                {
                    succeeded = await ExecuteUseCardAsync(
                        action,
                        requiredClientCount,
                        gameStateBroadcaster,
                        movementBroadcaster);
                }
                else if (string.Equals(action.type, "roll", StringComparison.Ordinal))
                {
                    succeeded = await ExecuteRollAsync(
                        action,
                        requiredClientCount,
                        gameStateBroadcaster,
                        movementBroadcaster);
                }
                else
                {
                    _gameFlowService.MoveToNextTurn();
                    _cardFlowService.ServerResetActionCardLimit();
                    succeeded = true;
                }

                if (!succeeded)
                {
                    return CardScenarioRunResult.Fail(
                        $"Action {i} failed ({action.type}).");
                }
            }

            return VerifyScenario(scenario);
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

            UniTask<bool> useTask = _cardFlowService.ServerTryUseCardAsync(
                player,
                handCard.InstanceId,
                selection,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);

            CardScenarioCounter[] counters =
                action.counters ?? Array.Empty<CardScenarioCounter>();
            for (int i = 0; i < counters.Length; i++)
            {
                await UniTask.Yield();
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
            }

            PassCurrentResponseWindow();
            return await useTask;
        }

        private async UniTask<bool> ExecuteRollAsync(
            CardScenarioAction action,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_gameFlowService.IsPlayerTurn(action.playerId) ||
                action.dice is < 1 or > 6)
            {
                return false;
            }

            await _diceTurnService.HandleScenarioRollDiceAsync(
                action.playerId,
                action.dice,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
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
                    string.Equals(action.type, "nextTurn", StringComparison.Ordinal);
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
            CardScenarioDefinition scenario)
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
                return CardScenarioRunResult.Fail(
                    $"Scenario '{scenario.name}' failed:\n- " +
                    string.Join("\n- ", failures));
            }

            return CardScenarioRunResult.Pass(
                $"Scenario '{scenario.name}' passed ({scenario.actions.Length} actions).");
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
    }

    [Serializable]
    internal sealed class CardScenarioExpectation
    {
        public int turnPlayerId;
        public int winnerPlayerId;
        public CardScenarioExpectedPlayer[] players;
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
