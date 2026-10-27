// Run with Unity CLI: command script eval_file Tests/UnityChecks/SlotDescription.cs
var source = UnityEngine.Object.FindFirstObjectByType<Runtime.Game.Board.BoardGeneratorView>();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var type = typeof(Runtime.Game.Board.BoardGeneratorView);
var host = new UnityEngine.GameObject("Slot description check");
host.SetActive(false);
var settings = UnityEngine.ScriptableObject.CreateInstance<Runtime.Game.Board.BoardMapSettings>();
try
{
    var view = host.AddComponent<Runtime.Game.Board.BoardGeneratorView>();
    var root = UnityEngine.Object.Instantiate((UnityEngine.GameObject)type.GetField("slotDescriptionRoot", flags).GetValue(source), host.transform);
    var text = root.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
    var group = root.GetComponent<UnityEngine.CanvasGroup>();
    type.GetField("slotDescriptionRoot", flags).SetValue(view, root);
    type.GetField("slotDescriptionText", flags).SetValue(view, text);
    type.GetField("slotDescriptionGroup", flags).SetValue(view, group);
    type.GetField("_boardService", flags).SetValue(view, new Runtime.Game.Board.BoardService(settings));
    type.GetMethod("Awake", flags).Invoke(view, null);
    var camera = new UnityEngine.GameObject("Tooltip camera", typeof(UnityEngine.Camera)).GetComponent<UnityEngine.Camera>();
    camera.transform.SetParent(host.transform);
    type.GetField("_descriptionCamera", flags).SetValue(view, camera);
    var tile = new UnityEngine.GameObject("Tooltip tile").AddComponent<Runtime.Game.Board.TileObject>();
    tile.transform.SetParent(host.transform);
    var slotField = typeof(Runtime.Game.Board.TileObject).GetField("<Slot>k__BackingField", flags);
    var update = type.GetMethod("UpdateSlotDescription", flags);
    foreach (var slot in new Runtime.Game.Board.BoardSlotDefinition[] {
        new Runtime.Game.Board.DrawBoardSlotDefinition(1),
        new Runtime.Game.Board.DrawBoardSlotDefinition(1, Runtime.Game.Card.CardPoolIds.WildOnly),
        new Runtime.Game.Board.MoveBoardSlotDefinition(-2, 1) })
    {
        slotField.SetValue(tile, slot);
        view.ShowSlotDescription(tile);
        if (!root.activeSelf || !text.text.Contains(slot.Description))
            throw new System.Exception("Effect description was not displayed.");
        foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
        {
            camera.transform.rotation = UnityEngine.Quaternion.Euler(45f, yaw, 0f);
            type.GetField("_descriptionElapsed", flags).SetValue(view, 1f);
            update.Invoke(view, null);
            if (UnityEngine.Quaternion.Angle(root.transform.rotation, camera.transform.rotation) > 0.01f || group.alpha != 1f)
                throw new System.Exception("Tooltip must finish fading and remain parallel to the camera.");
        }
    }
    slotField.SetValue(tile, new Runtime.Game.Board.NormalBoardSlotDefinition(1));
    view.ShowSlotDescription(tile);
    if (root.activeSelf) throw new System.Exception("Normal slots must dismiss the description.");
    view.ShowSlotDescription(null);
    return "PASS: effect descriptions, four camera angles, completed fade, normal/null dismissal.";
}
finally
{
    UnityEngine.Object.DestroyImmediate(host);
    UnityEngine.Object.DestroyImmediate(settings);
}
