// Run with Unity CLI: command eval_file --file Tests/UnityChecks/BoardLayout.cs
var settings = UnityEngine.ScriptableObject.CreateInstance<Runtime.Game.Board.BoardMapSettings>();
var go = new UnityEngine.GameObject("Board layout check");
go.SetActive(false);
try
{
    var view = go.AddComponent<Runtime.Game.Board.BoardGeneratorView>();
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var type = view.GetType();
    type.GetField("tileSpacingX", flags).SetValue(view, 0.8f);
    type.GetField("_boardService", flags).SetValue(view, new Runtime.Game.Board.BoardService(settings));
    for (int player = 0; player < 4; player++)
        view.PlayerBoardInfos.Add(player, new Runtime.Game.Board.PlayerBoardInfo { PlayerId = player, PlayerLine = player });
    var rotation = type.GetMethod("GetTileRotation", flags);
    var center = type.GetMethod("GetSharedTileWorldPosition", flags);
    var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Board.TileObject>("Assets/Prefabs/TilePrefab.prefab");
    foreach (int count in new[] { 24, 48, 50, 52 })
    {
        settings.GetType().GetField("trackLength", flags).SetValue(settings, count);
        int steps = settings.TrackLength / 4;
        float width = ((UnityEngine.Vector3)center.Invoke(view, new object[] { steps })).x;
        float depth = ((UnityEngine.Vector3)center.Invoke(view, new object[] { steps * 2 })).z;
        if (UnityEngine.Mathf.Abs(width - depth) > 0.001f)
            throw new System.Exception("Board path must be square.");
        var expectedCorners = new[] {
            UnityEngine.Vector3.zero, new UnityEngine.Vector3(width, 0, 0),
            new UnityEngine.Vector3(width, 0, depth), new UnityEngine.Vector3(0, 0, depth) };
        for (int side = 0; side < 4; side++)
        {
            int tile = side * steps;
            var corner = (UnityEngine.Vector3)center.Invoke(view, new object[] { tile });
            if (UnityEngine.Vector3.Distance(corner, expectedCorners[side]) > 0.001f)
                throw new System.Exception("Every corner must have a playable tile.");
            var q = (UnityEngine.Quaternion)rotation.Invoke(view, new object[] { tile });
            var direction = view.GetTileWorldPosition(0, tile + 1) - view.GetTileWorldPosition(0, tile);
            var lanes = view.GetTileWorldPosition(3, tile) - view.GetTileWorldPosition(0, tile);
            if (UnityEngine.Mathf.Abs(UnityEngine.Vector3.Dot(direction.normalized, lanes.normalized)) > 0.001f ||
                UnityEngine.Vector3.Dot(q * UnityEngine.Vector3.forward, lanes.normalized) < 0.999f)
                throw new System.Exception("Tile rotation and virtual lanes must agree at every corner.");
        }
        var blocks = new UnityEngine.Bounds[settings.TrackLength];
        for (int index = 0; index < settings.TrackLength; index++)
        {
            for (int player = 0; player < 4; player++)
            {
                var tile = UnityEngine.Object.Instantiate(prefab, go.transform);
                tile.transform.position = view.GetTileWorldPosition(player, index);
                tile.transform.rotation = (UnityEngine.Quaternion)rotation.Invoke(view, new object[] { index });
                tile.SetFootprint(index % steps == 0 ? 3.2f : 0.8f, 0.8f);
                var renderer = (UnityEngine.MeshRenderer)typeof(Runtime.Game.Board.TileObject).GetField("tileRenderer", flags).GetValue(tile);
                if (player == 0) blocks[index] = renderer.bounds;
                else blocks[index].Encapsulate(renderer.bounds);
            }
            if (index % steps == 0 &&
                (UnityEngine.Mathf.Abs(blocks[index].size.x - 3.2f) > 0.001f ||
                 UnityEngine.Mathf.Abs(blocks[index].size.z - 3.2f) > 0.001f))
                throw new System.Exception("Corner must cover exactly 4x4 cells.");
        }
        for (int index = 0; index < blocks.Length; index++)
        {
            var a = blocks[index];
            var b = blocks[(index + 1) % blocks.Length];
            float gapX = UnityEngine.Mathf.Abs(a.center.x - b.center.x) - a.extents.x - b.extents.x;
            float gapZ = UnityEngine.Mathf.Abs(a.center.z - b.center.z) - a.extents.z - b.extents.z;
            if (UnityEngine.Mathf.Abs(UnityEngine.Mathf.Max(gapX, gapZ)) > 0.001f)
                throw new System.Exception("Adjacent blocks must touch without gaps or overlap.");
        }
    }
    return "PASS: 4x4 corners and all adjacent tile blocks touch; square path and 1x4 lanes preserved.";
}
finally
{
    UnityEngine.Object.DestroyImmediate(go);
    UnityEngine.Object.DestroyImmediate(settings);
}
