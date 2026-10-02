using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
using Runtime.Game.Board;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

// Run: dotnet run --project Tests/BoardSlots
var calls = new List<string>();
var board = new TestBoard();
var broadcaster = new TestBroadcaster(calls);
var presentations = new MovementPresentationCoordinator();
var resolver = new BoardSlotResolver(board, null, null, null, presentations);
var movement = new PlayerMovementData { PlayerId = 2, ToIndex = 7, TriggerBoardSlot = true };
board.Slot = new TestSlot(calls);
var pending = resolver.ResolveAsync(movement, null, broadcaster, 2);
if (string.Join(",", calls) != "announce:2:7:effect" || pending.Status.IsCompleted())
    throw new Exception("Effect must wait for the presentation barrier.");
presentations.Completion.TrySetResult();
await pending;
if (string.Join(",", calls) != "announce:2:7:effect,apply")
    throw new Exception("Tile must be announced before applying its effect.");
calls.Clear();
movement.TriggerBoardSlot = false;
await resolver.ResolveAsync(movement, null, broadcaster, 2);
movement.TriggerBoardSlot = true;
board.Slot = new NormalBoardSlotDefinition();
await resolver.ResolveAsync(movement, null, broadcaster, 2);
board.Slot = null;
await resolver.ResolveAsync(movement, null, broadcaster, 2);
if (calls.Count != 0)
    throw new Exception("Disabled, normal and missing tiles must not announce effects.");
Console.WriteLine("PASS: effect waits for presentation completion; disabled, normal and missing tiles skipped.");

sealed class TestBoard : IBoardService
{
    public BoardSlotDefinition Slot;
    public BoardSlotDefinition GetSlot(int index) => Slot;
}
sealed class TestSlot(List<string> calls) : BoardSlotDefinition
{
    public override void Resolve(in BoardSlotContext context) => calls.Add("apply");
}
sealed class TestBroadcaster(List<string> calls) : INetworkGameStateBroadcaster
{
    public void BroadcastBoardSlotTriggered(int presentationId, int playerId, int tileIndex, string description)
        => calls.Add($"announce:{playerId}:{tileIndex}:{description}");
}

// Minimal collaborators isolate the production resolver from Unity and transport.
namespace Runtime.Game.Board
{
    public interface IBoardService { BoardSlotDefinition GetSlot(int index); }
    public abstract class BoardSlotDefinition
    {
        public string Description => "effect";
        public abstract void Resolve(in BoardSlotContext context);
    }
    public sealed class NormalBoardSlotDefinition : BoardSlotDefinition
    {
        public override void Resolve(in BoardSlotContext context) { }
    }
    public readonly struct BoardSlotContext
    {
        public BoardSlotContext(int playerId, GameFlow.IPlayerMovementService movement,
            Card.ICardService cards, NetworkPlayerRegistry players, Card.GameplayResolutionOutput output) { }
    }
}
namespace Runtime.Game.Card
{
    public interface ICardService { }
    public class GameplayResolutionOutput { }
}
namespace Runtime.Game.GameFlow { public interface IPlayerMovementService { } }
namespace Runtime.Game.Network
{
    public class NetworkPlayerRegistry { }
    public interface INetworkGameStateBroadcaster
    {
        void BroadcastBoardSlotTriggered(int presentationId, int playerId, int tileIndex, string description);
    }
}
namespace Runtime.Game.Serialization
{
    public struct PlayerMovementData
    {
        public int PlayerId, ToIndex;
        public bool TriggerBoardSlot;
    }
}

namespace Runtime.Game.Presentation
{
    public sealed class MovementPresentationCoordinator
    {
        public readonly UniTaskCompletionSource Completion = new();
        public int BeginNext() => 1;
        public UniTask WaitForAllClientsAsync(int id, int count, CancellationToken cancellationToken)
        {
            if (id != 1 || count != 2)
                throw new Exception("Wrong presentation barrier.");
            return Completion.Task;
        }
    }
}
