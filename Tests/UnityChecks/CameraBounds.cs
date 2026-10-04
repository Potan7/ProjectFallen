// Run with Unity CLI: command eval_file --file Tests/UnityChecks/CameraBounds.cs
var root = new UnityEngine.GameObject("Camera bounds check");
root.SetActive(false);
try
{
    var view = root.AddComponent<Runtime.Game.Board.BoardGeneratorView>();
    var tracker = root.AddComponent<Runtime.Game.Presentation.CameraTracker>();
    var anchor = new UnityEngine.GameObject("Anchor").transform;
    anchor.SetParent(root.transform);
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    typeof(Runtime.Game.Board.BoardGeneratorView).GetField("slotDescriptionRoot", flags).SetValue(view, root);
    typeof(Runtime.Game.Board.BoardGeneratorView).GetField("<BoardCenter>k__BackingField", flags)
        .SetValue(view, new UnityEngine.Vector3(10f, 0f, -5f));
    typeof(Runtime.Game.Board.BoardGeneratorView).GetField("<FieldSize>k__BackingField", flags).SetValue(view, 20f);
    typeof(Runtime.Game.Presentation.CameraTracker).GetField("_view", flags).SetValue(tracker, view);
    typeof(Runtime.Game.Presentation.CameraTracker).GetField("_focusAnchor", flags).SetValue(tracker, anchor);
    anchor.position = new UnityEngine.Vector3(10f, 3f, -5f);
    tracker.MoveManual(new UnityEngine.Vector3(100f, 0f, -100f));
    if (anchor.position != new UnityEngine.Vector3(20f, 3f, -15f))
        throw new System.Exception("Camera must stop at the board edges and preserve height.");
    tracker.MoveManual(new UnityEngine.Vector3(-200f, 0f, 200f));
    if (anchor.position != new UnityEngine.Vector3(0f, 3f, 5f))
        throw new System.Exception("Camera must stop at the opposite board edges.");
    tracker.MoveManual(new UnityEngine.Vector3(1f, 0f, -1f));
    if (anchor.position != new UnityEngine.Vector3(1f, 3f, 4f))
        throw new System.Exception("Camera must move back inward immediately at an edge.");
    typeof(Runtime.Game.Board.BoardGeneratorView).GetField("<FieldSize>k__BackingField", flags).SetValue(view, 0f);
    tracker.MoveManual(UnityEngine.Vector3.right);
    if (anchor.position != new UnityEngine.Vector3(1f, 3f, 4f))
        throw new System.Exception("Camera must wait for board generation before panning.");
    UnityEngine.Debug.Log("Camera bounds checks passed.");
}
finally
{
    UnityEngine.Object.DestroyImmediate(root);
}
