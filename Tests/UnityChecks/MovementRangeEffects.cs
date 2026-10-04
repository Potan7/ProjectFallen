// unity command eval_file --file Tests/UnityChecks/MovementRangeEffects.cs
void Check(bool condition, string message)
{
    if (!condition) throw new System.Exception(message);
}
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var root = new UnityEngine.GameObject("Movement range system check");
root.SetActive(false);
try
{
    var owner = root.AddComponent<Runtime.Game.Network.NetworkPlayer>();
    owner.CurrentPosition.SetInitialValues(10);
    var players = new Runtime.Game.Network.NetworkPlayerRegistry();
    ((System.Collections.Generic.Dictionary<int, Runtime.Game.Network.NetworkPlayer>)players.GetType()
        .GetField("_players", flags).GetValue(players)).Add(0, owner);
    var ranges = new Runtime.Game.GameFlow.MovementRangeEffectService();
    ranges.Add("core:popstar", 0, 3, 2);
    var walk = Runtime.Game.Serialization.MovementType.WalkAndJump;
    var slide = Runtime.Game.Serialization.MovementType.Slide;
    var path = ranges.BuildBlockedPath(1, 13, 16, walk, players, out int destination);
    Check(destination == 13 && path.Length == 6, "Three cancelled steps must still produce three forward/pull pairs.");
    for (int i = 0; i < path.Length; i++)
        Check(path[i].ToIndex == (i % 2 == 0 ? 14 : 13) && path[i].MoveType == (i % 2 == 0 ? walk : slide),
            "Blocked forward movement must alternate advance and slide back.");
    path = ranges.BuildBlockedPath(1, 11, 16, walk, players, out destination);
    Check(destination == 13 && path.Length == 8 && path[0].ToIndex == 12 && path[1].ToIndex == 13,
        "Legal steps must happen before the remaining blocked attempts.");
    path = ranges.BuildBlockedPath(1, 7, 4, walk, players, out destination);
    Check(destination == 7 && path.Length == 6 && path[0].ToIndex == 6 && path[1].ToIndex == 7,
        "Backward range crossing must also alternate attempt and return.");
    Check(ranges.BuildBlockedPath(1, 11, 12, walk, players, out destination) == null && destination == 12,
        "Unblocked movement must retain the normal presentation.");
    Check(ranges.BuildBlockedPath(0, 10, 20, walk, players, out destination) == null,
        "An owner must not be constrained by its own range.");
    path = ranges.BuildBlockedPath(1, 13, 20, Runtime.Game.Serialization.MovementType.Teleport, players, out destination);
    Check(path.Length == 2 && path[0].ToIndex == 20 && path[1].ToIndex == 13 && destination == 13,
        "Teleport must show its attempt followed by the server correction.");
    Check(ranges.TryGetFollowerDestination(0, 10, 16, 9, out destination) && destination == 13,
        "The common range system must retain simultaneous following.");
    Check(!ranges.TryGetFollowerDestination(0, 10, 16, 14, out destination),
        "Pawns initially outside the range must not become followers.");

    ranges.Clear();
    ranges.Add("test:other_card", 0, 5, 3);
    path = ranges.BuildBlockedPath(1, 15, 17, walk, players, out destination);
    Check(destination == 15 && path.Length == 4 && path[0].ToIndex == 16,
        "Another source and another radius must use the same blocking system.");
    var effects = new System.Collections.Generic.List<Runtime.Game.Serialization.PersistentCardEffectState>();
    ranges.CollectPersistentEffects(effects);
    Check(effects[0].CardNamespaceId == "test:other_card" && effects[0].BlockRadius == 5 && effects[0].RemainingTurns == 3,
        "Public profile/map displays must describe the registered source, radius and lifetime.");
    ranges.ProcessTurnStarted(1);
    Check(ranges.CountSource("test:other_card") == 1, "Other players' turns must not expire the range.");
    ranges.ProcessTurnStarted(0); ranges.ProcessTurnStarted(0); ranges.ProcessTurnStarted(0);
    Check(ranges.CountSource("test:other_card") == 0, "Owner turns must expire the registered effect.");

    var assembly = typeof(Runtime.Game.Serialization.PlayerMovementData).Assembly;
    foreach (string type in new[] { "GeneratedWriters___Internal", "GeneratedReaders___Internal" })
        assembly.GetType("FishNet.Serializing.Generated." + type).GetMethod("InitializeOnce",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
    var writer = FishNet.Serializing.WriterPool.Retrieve();
    try
    {
        writer.Write(new Runtime.Game.Serialization.PlayerMovementData { PlayerId = 1, FromIndex = 15, ToIndex = 15, Path = path });
        var reader = FishNet.Serializing.ReaderPool.Retrieve(writer.GetArraySegment(), null);
        try
        {
            var decoded = reader.Read<Runtime.Game.Serialization.PlayerMovementData>();
            Check(decoded.ToIndex == 15 && decoded.Path.Length == 4 && decoded.Path[1].MoveType == slide,
                "FishNet must transmit attempted motion separately from the authoritative destination.");
        }
        finally { reader.Store(); }
    }
    finally { writer.Store(); }
}
finally { UnityEngine.Object.DestroyImmediate(root); }
return "PASS: repeated forward/pull, legal progress, backward and teleport correction, unchanged ordinary moves, following, independent sources/radii/lifetimes, FishNet path round trip.";
