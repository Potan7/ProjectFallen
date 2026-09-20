using System;
using System.Collections.Generic;
using Runtime.Game.Board;
using Runtime.Game.Card;

// dotnet run --project Tests/VirtualBoard
var tiles = new HashSet<BoardTileKey>();
var condition = new PlayerLandedOnBoundTileCondition();
for (int target = 0; target < 4; target++)
{
    tiles.Add(new BoardTileKey(target, 8));
    var trap = new ArmedTrapInstance { Binding = TrapBinding.ForBoardTile(target, 8) };
    for (int visitor = 0; visitor < 4; visitor++)
    {
        var landed = new PlayerLandedTriggerPayload { SubjectPlayerId = visitor, TileIndex = 8 };
        if (condition.IsSatisfied(trap, landed) != (target == visitor))
            throw new Exception("A virtual lane trap affected another player.");
        landed.TileIndex = 9;
        if (condition.IsSatisfied(trap, landed))
            throw new Exception("A trap affected another tile.");
    }
}
if (tiles.Count != 4)
    throw new Exception("Virtual lanes must retain separate tile identities.");
Console.WriteLine("PASS: four virtual lanes keep independent tile keys and trap activation.");

namespace Runtime.Game.Card
{
    public class ArmedTrapInstance { public TrapBinding Binding; }
    public abstract class TrapTriggerPayload { }
    public class PlayerLandedTriggerPayload : TrapTriggerPayload
    {
        public int SubjectPlayerId, TileIndex;
    }
    public abstract class TrapTriggerCondition
    {
        public abstract bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload);
    }
}
