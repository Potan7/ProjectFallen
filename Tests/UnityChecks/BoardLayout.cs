// Run with Unity CLI: command eval_file --file Tests/UnityChecks/BoardLayout.cs
var settings = UnityEngine.ScriptableObject.CreateInstance<Runtime.Game.Board.BoardMapSettings>();
var go = new UnityEngine.GameObject("Board layout check");
go.SetActive(false);
try
{
    var view = go.AddComponent<Runtime.Game.Board.BoardGeneratorView>();
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var type = view.GetType();
    type.GetField("tileSpacingX", flags).SetValue(view, 1f);
    type.GetField("_boardService", flags).SetValue(view, new Runtime.Game.Board.BoardService(settings));
    for (int player = 0; player < 4; player++)
        view.PlayerBoardInfos.Add(player, new Runtime.Game.Board.PlayerBoardInfo { PlayerId = player, PlayerLine = player });
    var rotation = type.GetMethod("GetTileRotation", flags);
    var center = type.GetMethod("GetSharedTileWorldPosition", flags);
    var tileWidth = type.GetMethod("GetTileWidth", flags);
    var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Board.TileObject>("Assets/Prefabs/TilePrefab.prefab");
    foreach (int count in new[] { 8, 24, 48, 50, 52 })
    {
        settings.GetType().GetField("trackLength", flags).SetValue(settings, count);
        int steps = settings.TrackLength / 4;
        float width = ((UnityEngine.Vector3)center.Invoke(view, new object[] { steps })).x;
        float depth = ((UnityEngine.Vector3)center.Invoke(view, new object[] { steps * 2 })).z;
        if (UnityEngine.Mathf.Abs(width - depth) > 0.001f)
            throw new System.Exception("Board path must be square.");
        var expectedCorners = new[] {
            UnityEngine.Vector3.zero, new UnityEngine.Vector3(width, steps * 0.08f, 0),
            new UnityEngine.Vector3(width, steps * 0.16f, depth), new UnityEngine.Vector3(0, steps * 0.24f, depth) };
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
                tile.SetFootprint((float)tileWidth.Invoke(view, new object[] { index }), 1f);
                var renderer = (UnityEngine.MeshRenderer)typeof(Runtime.Game.Board.TileObject).GetField("tileRenderer", flags).GetValue(tile);
                var local = renderer.localBounds;
                var top = new UnityEngine.Bounds(renderer.transform.TransformPoint(new UnityEngine.Vector3(local.min.x, local.max.y, local.min.z)), UnityEngine.Vector3.zero);
                foreach (float x in new[] {local.min.x, local.max.x})
                    foreach (float z in new[] {local.min.z, local.max.z})
                        top.Encapsulate(renderer.transform.TransformPoint(new UnityEngine.Vector3(x, local.max.y, z)));
                if (player == 0) blocks[index] = top;
                else blocks[index].Encapsulate(top);
                if (UnityEngine.Vector3.Distance(view.GetMovementWorldPosition(player, index), tile.transform.position) > 0.001f)
                    throw new System.Exception("Movement must land exactly on every tile, including corners.");
            }
            if (index % steps == 0 &&
                (UnityEngine.Mathf.Abs(blocks[index].size.x - 4f) > 0.001f ||
                 UnityEngine.Mathf.Abs(blocks[index].size.z - 4f) > 0.001f))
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
            if (a.size.y > 0.001f)
                throw new System.Exception("Every tile must be horizontal.");
            if (index + 1 < blocks.Length)
            {
                bool changesFloor = true;
                float expectedRise = 0.08f;
                if (UnityEngine.Mathf.Abs(b.min.y - a.max.y - expectedRise) > 0.001f)
                    throw new System.Exception("Every successive tile must rise by one small step.");
                for (int player = 0; player < 4; player++)
                {
                    var start = view.GetTileWorldPosition(player, index);
                    var end = view.GetTileWorldPosition(player, index + 1);
                    for (int sample = 1; sample < 20; sample++)
                    {
                        float t = sample / 20f;
                        var position = view.GetMovementWorldPosition(player, index + t);
                        if (!changesFloor && UnityEngine.Mathf.Abs(position.y - start.y) > 0.001f)
                            throw new System.Exception("Same-floor movement must slide horizontally.");
                        if (changesFloor && t <= 0.35f &&
                            (UnityEngine.Mathf.Abs(position.x - start.x) > 0.001f || UnityEngine.Mathf.Abs(position.z - start.z) > 0.001f))
                            throw new System.Exception("Piece must rise before moving into the step.");
                        if (changesFloor && t > 0.35f && position.y < end.y - 0.001f)
                            throw new System.Exception("Step traversal must stay above the upper platform.");
                    }
                }
            }
        }
        if (blocks[blocks.Length - 1].min.y <= blocks[0].max.y)
            throw new System.Exception("Finish must remain above the start, without wrapping down.");
    }
    return "PASS: 8/24/48/50/52 settings; small per-tile steps, enlarged square tiles, 4x4 corners, step clearance, exact landing.";
}
finally
{
    UnityEngine.Object.DestroyImmediate(go);
    UnityEngine.Object.DestroyImmediate(settings);
}
