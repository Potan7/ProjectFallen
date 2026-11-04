using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

// Unity CLI: command run_script --file Tools/Tests/CardDiceOrdering.cs.
public static class CardDiceOrdering
{
    public static async Task<string> Run()
    {
        var players = new NetworkPlayerRegistry();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        for (int sum = 3; sum <= 18; sum++)
        {
            var phase2 = new Phase2CardStateService();
            phase2.ArmCantGo(0, 1);
            phase2.ProcessTurnStart(0, out _);
            phase2.ProcessTurnStart(0, out _);
            var movement = new Movement();
            var broadcaster = new Broadcaster();
            var service = new TurnStartService(null, players, phase2, null, new DiceService(), movement,
                new TrapTriggerResolver(null, null), null, null, null, new VictoryService(null, players, new GameFlowService()), null, null);
            var task = (UniTask<bool>)typeof(TurnStartService).GetMethod("ResolveCantGoAsync", flags)
                .Invoke(service, new object[] { 0, sum, broadcaster, null });
            if (task.Status != UniTaskStatus.Pending || movement.Calls != 0 || broadcaster.Results.Length != 3 ||
                broadcaster.Results.Any(value => value < 1 || value > 6) || broadcaster.Results.Sum() != sum)
                throw new Exception($"Three-dice presentation order or decomposition failed for sum {sum}.");
            broadcaster.Completed.TrySetResult();
            await task;
            if (movement.Calls != 1 || movement.Amount != -sum)
                throw new Exception("Card movement did not use the presented total.");
        }

        var evenMovement = new Movement();
        var evenBroadcaster = new Broadcaster();
        using var sessionSettings = new GameSessionSettings(2);
        var phase4 = new Phase4CardStateService(new DiceService(), evenMovement, null, players, null, sessionSettings);
        phase4.AttachBroadcaster(evenBroadcaster);
        var trapType = typeof(Phase4CardStateService).GetNestedType("EvenTileTrap", BindingFlags.NonPublic);
        var trap = Activator.CreateInstance(trapType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null, new object[] { -1, 0 }, null);
        var tiles = (IDictionary)typeof(Phase4CardStateService).GetField("_evenTiles", flags).GetValue(phase4);
        tiles.Add(new Runtime.Game.Board.BoardTileKey(1, 3), trap);
        phase4.DebugQueueChoice(1, 0);
        phase4.DebugQueueDice(4);
        var output = new GameplayResolutionOutput();
        var evenTask = phase4.TryResolveEvenTileAsync(1, 3, output);
        if (evenTask.Status != UniTaskStatus.Pending || evenMovement.Calls != 0 || evenBroadcaster.Results[0] != 4)
            throw new Exception("Odd/even card applied effects before its independent die finished.");
        evenBroadcaster.Completed.TrySetResult();
        if (!await evenTask || evenMovement.Amount != 3 || !output.GameLogs.Any(log => log.Contains("주사위 4")))
            throw new Exception("Odd/even card did not use the presented server result.");
        return "PASS: three-dice totals 3–18 and independent odd/even roll wait for presentation before movement; card rolls never overwrite the turn die result.";
    }

    private sealed class Movement : IPlayerMovementService
    {
        public int Calls, Amount;
        public bool TryMoveBy(int playerId, int amount, MovementType type, out PlayerMovementData data)
        { Calls++; Amount = amount; data = default; return false; }
        public bool TryMoveTo(int playerId, int destination, MovementType type, out PlayerMovementData data)
        { data = default; throw new Exception("Unexpected teleport."); }
    }

    private sealed class Broadcaster : INetworkGameStateBroadcaster, IPhase4ChoiceBroadcaster
    {
        public readonly UniTaskCompletionSource Completed = new();
        public int[] Results;
        public UniTask PlayDicePresentationAsync(int result, int count) => PlayDicePresentationAsync(new[] { result }, count);
        public UniTask PlayDicePresentationAsync(int[] results, int count) { Results = results; return Completed.Task; }
        public UniTask AdjustDicePresentationAsync(int result, int count) => throw new Exception("Unexpected adjustment.");
        public void SetLastDiceResult(int value) => throw new Exception("Card roll overwrote turn die.");
        public void BroadcastDiceRoll(int player, int raw, int resolved) => throw new Exception("Card roll reported as turn die.");
        public void RequestPhase4Choice(int request, int player, Phase4ChoicePrompt prompt) { }
        public void CancelPhase4Choice(int request, int player) { }
        public void SetEvenTileIndicator(int instance, int owner, int player, int tile, bool visible) { }
        public void BroadcastCardUseStarted(int play, int entry, int player, ulong card, bool concealed, bool waits,
            CardUseSelection selection, int rootEntry, int rootPlayer, ulong rootCard, bool rootConcealed,
            CardUseSelection rootSelection, bool rootTrap, float timeout) { }
        public void BroadcastCardUseResolved(int play) { }
        public void BroadcastCardChainResolved(int play, string summary, string detail) { }
        public void BroadcastActionCardLimitReached(bool reached) { }
        public void BroadcastGameLog(string message) { }
        public void BroadcastBoardSlotTriggered(int presentation, int player, int tile, string description) { }
        public void BroadcastTrapPlacement(ArmedTrapInstance trap) { }
        public void BroadcastTrapRemoval(ArmedTrapInstance trap) { }
        public void BroadcastVictory(int player) => throw new Exception("Unexpected victory.");
    }
}
