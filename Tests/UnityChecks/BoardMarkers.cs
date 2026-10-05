// Run with Unity CLI: command eval_file --file Tests/UnityChecks/BoardMarkers.cs
var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Board.BoardMapSettings>("Assets/ScriptableObjects/DefaultBoardMapSettings.asset");
var data = new UnityEditor.SerializedObject(settings);
var slots = data.FindProperty("slots");
var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Board.TileObject>("Assets/Prefabs/TilePrefab.prefab");
int checkedMarkers = 0;
for (int i = 0; i < slots.arraySize; i++)
{
    var slot = (Runtime.Game.Board.BoardSlotDefinition)slots.GetArrayElementAtIndex(i).managedReferenceValue;
    if (slot is Runtime.Game.Board.NormalBoardSlotDefinition)
    {
        if (slot.MarkerPrefab != null) throw new System.Exception("Normal tile must not have a special marker.");
        continue;
    }
    if (slot.MarkerPrefab == null) throw new System.Exception("Special marker missing.");
    foreach (float width in new[] { 0.8f, 3.2f })
    {
        var tile = UnityEngine.Object.Instantiate(prefab);
        try
        {
            tile.SetFootprint(width, 0.8f);
            tile.Initialize(0, 0, slot, null, null, null);
            var field = typeof(Runtime.Game.Board.TileObject).GetField("_slotMarker", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var marker = (UnityEngine.GameObject)field.GetValue(tile);
            if (marker == null || UnityEngine.Vector3.Distance(marker.transform.lossyScale, slot.MarkerPrefab.transform.localScale) > 0.001f)
                throw new System.Exception("Marker must retain its scale on corner tiles.");
            if (marker.GetComponentsInChildren<UnityEngine.Collider>().Length != 0)
                throw new System.Exception("Marker must not block tile clicks.");
            var block = new UnityEngine.MaterialPropertyBlock();
            var renderers = marker.GetComponentsInChildren<UnityEngine.MeshRenderer>();
            if (renderers.Length == 0) throw new System.Exception("Marker must have a visible renderer.");
            foreach (var renderer in renderers)
            {
                renderer.GetPropertyBlock(block);
                if (block.GetColor("_BaseColor") != slot.DisplayColor || block.GetColor("_Color") != slot.DisplayColor)
                    throw new System.Exception("Marker must display its slot color, including the purple wild tile.");
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(tile.gameObject); }
    }
    checkedMarkers++;
}
return "PASS: " + checkedMarkers + " special marker types, slot colors, normal tile exclusion, corner scale and unobstructed input.";
