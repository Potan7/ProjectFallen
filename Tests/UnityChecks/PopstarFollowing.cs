// unity command eval_file --file Tests/UnityChecks/PopstarFollowing.cs
void Check(bool condition, string message)
{
    if (!condition) throw new System.Exception(message);
}
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var forward = new Runtime.Game.Serialization.FollowingMovementData { PlayerId = 1, FromIndex = 9, ToIndex = 13 };
Check(forward.GetVisualPosition(10, 16) == 9, "Follower moved before leaving the radius.");
Check(forward.GetVisualPosition(12, 16) == 9, "Follower moved at the radius boundary.");
Check(forward.GetVisualPosition(12.25f, 16) == 9.25f, "Follower must slide as soon as the caster crosses the boundary.");
Check(forward.GetVisualPosition(16, 16) == 13, "Follower must finish at the server destination.");
var backward = new Runtime.Game.Serialization.FollowingMovementData { PlayerId = 2, FromIndex = 12, ToIndex = 7 };
Check(backward.GetVisualPosition(10, 4) == 12, "Backward follower moved too early.");
Check(backward.GetVisualPosition(8.75f, 4) == 11.75f, "Backward follower must slide at the boundary.");
Check(backward.GetVisualPosition(4, 4) == 7, "Backward follower destination differs from server.");

var movement = new Runtime.Game.Serialization.PlayerMovementData
{
    PresentationId = 17, PlayerId = 0, FromIndex = 10, ToIndex = 16,
    MoveType = Runtime.Game.Serialization.MovementType.WalkAndJump,
};
var additional = new[]
{
    new Runtime.Game.Serialization.PlayerMovementData { PlayerId = 1, FromIndex = 9, ToIndex = 13, MoveType = Runtime.Game.Serialization.MovementType.Slide },
    new Runtime.Game.Serialization.PlayerMovementData { PlayerId = 2, FromIndex = 11, ToIndex = 13, MoveType = Runtime.Game.Serialization.MovementType.Slide },
};
object boxed = movement;
typeof(Runtime.Game.Serialization.PlayerMovementData).GetField("AdditionalMovements", flags).SetValue(boxed, additional);
var output = new Runtime.Game.Card.GameplayResolutionOutput();
output.AddMovement((Runtime.Game.Serialization.PlayerMovementData)boxed);
Check(output.Movements.Count == 3, "Every pawn must retain its arrival checkpoint.");
movement = output.Movements[0];
Check(movement.FollowingMovements.Length == 2, "Both followers must share the caster presentation.");
for (int i = 0; i < output.Movements.Count; i++)
{
    Check(output.Movements[i].PlayerId == i, "Arrival checkpoint order changed.");
    Check((bool)typeof(Runtime.Game.Serialization.PlayerMovementData).GetField("SkipPresentation", flags).GetValue(output.Movements[i]) == (i > 0),
        "Only follower checkpoints must skip their duplicate presentation.");
}

var assembly = typeof(Runtime.Game.Serialization.PlayerMovementData).Assembly;
foreach (string type in new[] { "GeneratedWriters___Internal", "GeneratedReaders___Internal" })
    assembly.GetType("FishNet.Serializing.Generated." + type).GetMethod("InitializeOnce",
        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
var writer = FishNet.Serializing.WriterPool.Retrieve();
try
{
    writer.Write(movement);
    var reader = FishNet.Serializing.ReaderPool.Retrieve(writer.GetArraySegment(), null);
    try
    {
        var decoded = reader.Read<Runtime.Game.Serialization.PlayerMovementData>();
        Check(decoded.PresentationId == 17 && decoded.FollowingMovements.Length == 2 &&
            decoded.FollowingMovements[0].FromIndex == 9 && decoded.FollowingMovements[1].ToIndex == 13,
            "FishNet must transmit the authorized followers and their destinations.");
    }
    finally { reader.Store(); }
}
finally { writer.Store(); }

var root = new UnityEngine.GameObject("Popstar simultaneous follow check");
root.SetActive(false);
var settings = UnityEngine.ScriptableObject.CreateInstance<Runtime.Game.Board.BoardMapSettings>();
try
{
    var board = root.AddComponent<Runtime.Game.Board.BoardGeneratorView>();
    board.GetType().GetField("_boardService", flags).SetValue(board, new Runtime.Game.Board.BoardService(settings));
    var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Presentation.PlayerPiece.PlayerPieceView>("Assets/Prefabs/Player/PlayerPiece.prefab");
    var pieces = new Runtime.Game.Presentation.PlayerPiece.PlayerPieceView[3];
    for (int i = 0; i < pieces.Length; i++)
    {
        pieces[i] = UnityEngine.Object.Instantiate(prefab, root.transform);
        pieces[i].GetType().GetProperty("PlayerId").SetValue(pieces[i], i);
        pieces[i].GetType().GetField("_boardGenerator", flags).SetValue(pieces[i], board);
        board.PlayerBoardInfos.Add(i, new Runtime.Game.Board.PlayerBoardInfo { PlayerId = i, PlayerLine = i, PlayerPiece = pieces[i] });
    }
    pieces[0].GetType().GetField("_activeMovement", flags).SetValue(pieces[0], movement);
    var update = pieces[0].GetType().GetMethod("UpdateFollowingPieces", flags);
    update.Invoke(pieces[0], new object[] { 12.25f, false });
    Check(pieces[1].VisualTilePosition == 9.25f && pieces[2].VisualTilePosition == 11f,
        "Each follower must start at its own radius boundary.");
    Check(UnityEngine.Vector3.Distance(pieces[1].transform.position, board.GetMovementWorldPosition(1, 9.25f)) < 0.001f,
        "Follower must slide along its own board lane.");
    update.Invoke(pieces[0], new object[] { 15.5f, false });
    Check(pieces[1].VisualTilePosition == 12.5f && pieces[2].VisualTilePosition == 12.5f,
        "Multiple followers must slide together across corners.");
    update.Invoke(pieces[0], new object[] { 16f, true });
    Check(pieces[1].CurrentTileIndex == 13 && pieces[2].CurrentTileIndex == 13,
        "Every follower must finish before the shared completion acknowledgement.");
}
finally
{
    UnityEngine.Object.DestroyImmediate(root);
    UnityEngine.Object.DestroyImmediate(settings);
}
return "PASS: immediate forward/backward range crossing, multiple simultaneous followers, board lane/corner positions, arrival checkpoints, FishNet movement round trip, shared final positions.";
