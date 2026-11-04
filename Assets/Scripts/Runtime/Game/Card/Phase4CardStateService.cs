using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Board;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    public enum Phase4ChoicePrompt
    {
        PrisonersDilemma,
        OddEven,
        PotatoDirection,
    }

    public interface IPhase4ChoiceBroadcaster
    {
        UniTask PlayDicePresentationAsync(int result, int requiredClientCount);
        void RequestPhase4Choice(
            int requestId,
            int playerId,
            Phase4ChoicePrompt prompt);

        void CancelPhase4Choice(int requestId, int playerId);
        void SetEvenTileIndicator(
            int instanceId,
            int ownerPlayerId,
            int playerId,
            int tileIndex,
            bool visible);
    }

    public sealed class Phase4CardStateService
    {
        private static readonly TimeSpan ChoiceTimeout = TimeSpan.FromSeconds(10);

        private readonly IDiceService _dice;
        private readonly IPlayerMovementService _movement;
        private readonly ICardService _cards;
        private readonly NetworkPlayerRegistry _players;
        private readonly IBoardService _board;
        private readonly GameSessionSettings _sessionSettings;
        private readonly Dictionary<int, PendingChoice> _pendingChoices = new();
        private readonly Dictionary<BoardTileKey, EvenTileTrap> _evenTiles = new();
        private readonly Dictionary<int, Queue<int>> _debugChoices = new();
        private readonly Queue<int> _debugDice = new();

        private IPhase4ChoiceBroadcaster _broadcaster;
        private int _nextRequestId = 1;
        private int _nextEvenTileInstanceId = -1;

        public int ActiveEvenTileCount => _evenTiles.Count;

        public Phase4CardStateService(
            IDiceService dice,
            IPlayerMovementService movement,
            ICardService cards,
            NetworkPlayerRegistry players,
            IBoardService board,
            GameSessionSettings sessionSettings)
        {
            _dice = dice;
            _movement = movement;
            _cards = cards;
            _players = players;
            _board = board;
            _sessionSettings = sessionSettings;
        }

        public void AttachBroadcaster(IPhase4ChoiceBroadcaster broadcaster)
        {
            _broadcaster = broadcaster;
        }

        public void ResendPending(int playerId)
        {
            foreach (var pair in _pendingChoices)
                if (pair.Value.PlayerId == playerId && pair.Value.Completion.Task.Status == UniTaskStatus.Pending)
                    _broadcaster?.RequestPhase4Choice(pair.Key, playerId, pair.Value.Prompt);
            foreach (var pair in _evenTiles)
                _broadcaster?.SetEvenTileIndicator(pair.Value.InstanceId, pair.Value.OwnerPlayerId,
                    pair.Key.PlayerId, pair.Key.TileIndex, true);
        }

        public async UniTask ResolvePrisonersDilemmaAsync(
            int ownerPlayerId,
            int targetPlayerId,
            GameplayResolutionOutput output)
        {
            if (output == null || ownerPlayerId == targetPlayerId)
                return;

            (int ownerChoice, int targetChoice) = await UniTask.WhenAll(
                RequestChoiceAsync(ownerPlayerId, Phase4ChoicePrompt.PrisonersDilemma, 0),
                RequestChoiceAsync(targetPlayerId, Phase4ChoicePrompt.PrisonersDilemma, 0));

            int ownerMove;
            int targetMove;
            if (ownerChoice == 0 && targetChoice == 0)
            {
                ownerMove = 2;
                targetMove = 2;
            }
            else if (ownerChoice == 1 && targetChoice == 1)
            {
                ownerMove = -2;
                targetMove = -2;
            }
            else
            {
                ownerMove = ownerChoice == 1 ? 4 : -3;
                targetMove = targetChoice == 1 ? 4 : -3;
            }

            AddMovement(ownerPlayerId, ownerMove, output);
            AddMovement(targetPlayerId, targetMove, output);
            output.AddGameLog(
                $"[죄수의 딜레마] P{ownerPlayerId + 1} {ChoiceName(ownerChoice)}, " +
                $"P{targetPlayerId + 1} {ChoiceName(targetChoice)}");
        }

        public bool TryArmEvenTile(
            int ownerPlayerId,
            int targetPlayerId,
            out int tileIndex)
        {
            tileIndex = -1;
            if (!_players.TryGet(targetPlayerId, out NetworkPlayer target))
                return false;

            tileIndex = _board.CalculateMovedPosition(target.CurrentPosition.Value, 3);
            var key = new BoardTileKey(targetPlayerId, tileIndex);
            if (!_evenTiles.ContainsKey(key))
            {
                var trap = new EvenTileTrap(
                    _nextEvenTileInstanceId--,
                    ownerPlayerId);
                _evenTiles.Add(key, trap);
                _broadcaster?.SetEvenTileIndicator(
                    trap.InstanceId,
                    trap.OwnerPlayerId,
                    targetPlayerId,
                    tileIndex,
                    true);
            }
            return true;
        }

        public async UniTask<bool> TryResolveEvenTileAsync(
            int playerId,
            int tileIndex,
            GameplayResolutionOutput output)
        {
            var key = new BoardTileKey(playerId, tileIndex);
            if (output == null || !_evenTiles.Remove(key, out EvenTileTrap trap))
                return false;

            _broadcaster?.SetEvenTileIndicator(
                trap.InstanceId,
                trap.OwnerPlayerId,
                playerId,
                tileIndex,
                false);
            int choice = await RequestChoiceAsync(playerId, Phase4ChoicePrompt.OddEven, 0);
            int dice = _debugDice.Count > 0 ? _debugDice.Dequeue() : _dice.RollDice();
            if (_broadcaster != null)
                await _broadcaster.PlayDicePresentationAsync(dice, _players.HumanClientCount);
            bool hit = dice % 2 == choice;

            if (hit)
            {
                AddMovement(playerId, 3, output);
                if (_players.TryGet(playerId, out NetworkPlayer player) &&
                    _cards.TryDrawCard("effect_draw", out string namespaceId))
                {
                    player.ServerAddCard(namespaceId);
                }
            }
            else if (_players.TryGet(playerId, out NetworkPlayer player))
            {
                AddMovement(playerId, -2, output);
                int discarded = player.ServerDiscardRandomCards(1);
                output.AddDiscardEvent(playerId, discarded);
            }

            output.AddGameLog(
                $"[이건 짝수야] P{playerId + 1}의 선택은 {(choice == 0 ? "짝수" : "홀수")}, " +
                $"주사위 {dice} → {(hit ? "적중" : "실패")}");
            return true;
        }

        public bool TrySubmitChoice(int requestId, int playerId, int choice)
        {
            return !_sessionSettings.IsPaused && choice is 0 or 1 &&
                   _pendingChoices.TryGetValue(requestId, out PendingChoice pending) &&
                   pending.PlayerId == playerId &&
                   pending.Completion.TrySetResult(choice);
        }

        public void DebugQueueChoice(int playerId, int choice)
        {
            if (choice is not (0 or 1))
                return;

            if (!_debugChoices.TryGetValue(playerId, out Queue<int> choices))
            {
                choices = new Queue<int>();
                _debugChoices.Add(playerId, choices);
            }

            choices.Enqueue(choice);
        }

        public void DebugQueueDice(int dice)
        {
            if (_dice.ValidateRoll(dice))
                _debugDice.Enqueue(dice);
        }

        public void Clear()
        {
            foreach (KeyValuePair<BoardTileKey, EvenTileTrap> entry in _evenTiles)
            {
                _broadcaster?.SetEvenTileIndicator(
                    entry.Value.InstanceId,
                    entry.Value.OwnerPlayerId,
                    entry.Key.PlayerId,
                    entry.Key.TileIndex,
                    false);
            }

            _evenTiles.Clear();
            _pendingChoices.Clear();
            _debugChoices.Clear();
            _debugDice.Clear();
            _nextRequestId = 1;
            _nextEvenTileInstanceId = -1;
        }

        private async UniTask<int> RequestChoiceAsync(
            int playerId,
            Phase4ChoicePrompt prompt,
            int defaultChoice)
        {
            var cancellationToken = _sessionSettings.CancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            if (_debugChoices.TryGetValue(playerId, out Queue<int> choices) &&
                choices.Count > 0)
            {
                return choices.Dequeue();
            }

            if (_broadcaster == null)
                return defaultChoice;

            int requestId = _nextRequestId++;
            var completion = new UniTaskCompletionSource<int>();
            _pendingChoices.Add(requestId, new PendingChoice(playerId, completion, prompt));
            _broadcaster.RequestPhase4Choice(requestId, playerId, prompt);

            try
            {
                (bool completed, int choice) = await UniTask.WhenAny(
                    completion.Task.AttachExternalCancellation(cancellationToken),
                    _sessionSettings.DelayAsync(ChoiceTimeout.TotalSeconds));
                await _sessionSettings.WaitUntilResumedAsync();
                if (!completed)
                    _broadcaster.CancelPhase4Choice(requestId, playerId);
                return completed ? choice : defaultChoice;
            }
            finally
            {
                _pendingChoices.Remove(requestId);
            }
        }

        private void AddMovement(
            int playerId,
            int amount,
            GameplayResolutionOutput output)
        {
            if (_movement.TryMoveBy(
                    playerId,
                    amount,
                    MovementType.WalkAndJump,
                    out PlayerMovementData movement))
            {
                movement.TriggerBoardSlot = false;
                output.AddMovement(movement);
            }
        }

        private static string ChoiceName(int choice) => choice == 0 ? "협력" : "배신";

        private readonly struct PendingChoice
        {
            public int PlayerId { get; }
            public UniTaskCompletionSource<int> Completion { get; }
            public Phase4ChoicePrompt Prompt { get; }

            public PendingChoice(int playerId, UniTaskCompletionSource<int> completion, Phase4ChoicePrompt prompt)
            {
                PlayerId = playerId;
                Completion = completion;
                Prompt = prompt;
            }
        }

        private readonly struct EvenTileTrap
        {
            public readonly int InstanceId;
            public readonly int OwnerPlayerId;

            public EvenTileTrap(int instanceId, int ownerPlayerId)
            {
                InstanceId = instanceId;
                OwnerPlayerId = ownerPlayerId;
            }
        }
    }
}
