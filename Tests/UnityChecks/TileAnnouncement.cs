// Run with Unity CLI: command script eval_file Tests/UnityChecks/TileAnnouncement.cs
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var type = typeof(Runtime.Game.UI.GamePlay.CardUseWindowView);
var source = UnityEngine.Resources.FindObjectsOfTypeAll<Runtime.Game.UI.GamePlay.CardUseWindowView>().First(v => v.gameObject.scene.IsValid());
var host = new UnityEngine.GameObject("Tile announcement check", typeof(UnityEngine.RectTransform));
host.SetActive(false);
try
{
    var window = host.AddComponent<Runtime.Game.UI.GamePlay.CardUseWindowView>();
    var view = UnityEngine.Object.Instantiate((Runtime.Game.UI.Common.UICardView)type.GetField("tileAnnouncementView", flags).GetValue(source), host.transform);
    // 비활성 상태로 저장된 뷰는 첫 표시 시 Awake가 아직 호출되지 않습니다.
    if (view.gameObject.activeSelf)
        throw new System.Exception("Regression check requires an initially inactive tile view.");
    var button = new UnityEngine.GameObject("Response", typeof(UnityEngine.RectTransform), typeof(UnityEngine.UI.Button));
    button.transform.SetParent(host.transform);
    type.GetField("tileAnnouncementView", flags).SetValue(window, view);
    type.GetField("cardContainer", flags).SetValue(window, host.transform);
    type.GetField("noResponseButton", flags).SetValue(window, button.GetComponent<UnityEngine.UI.Button>());
    var tileObject = new UnityEngine.GameObject("Tile");
    tileObject.SetActive(false);
    tileObject.transform.SetParent(host.transform);
    var tile = tileObject.AddComponent<Runtime.Game.Board.TileObject>();
    var slotField = tile.GetType().GetField("<Slot>k__BackingField", flags);
    var fields = new UnityEditor.SerializedObject(view);
    var title = (TMPro.TextMeshProUGUI)fields.FindProperty("cardName").objectReferenceValue;
    var description = (TMPro.TextMeshProUGUI)fields.FindProperty("cardDescription").objectReferenceValue;
    var image = (UnityEngine.UI.Image)fields.FindProperty("cardImage").objectReferenceValue;
    var slots = new Runtime.Game.Board.BoardSlotDefinition[] {
        new Runtime.Game.Board.DrawBoardSlotDefinition(1),
        new Runtime.Game.Board.DrawBoardSlotDefinition(1, Runtime.Game.Card.CardPoolIds.WildOnly),
        new Runtime.Game.Board.MoveBoardSlotDefinition(-2, 1) };
    var titles = new[] { "카드 획득", "와일드 카드", "이동 효과" };
    for (int i = 0; i < slots.Length; i++)
    {
        slotField.SetValue(tile, slots[i]);
        window.ShowTileAnnouncement(new Runtime.Game.UI.GamePlay.BoardSlotAnnouncement(1, 0, 11, slots[i].Description), tile.transform, slots[i].DisplayColor);
        if (!title.text.Contains(titles[i]) || description.text != slots[i].Description || image.color.r > 0.1f || view.GetComponent<UnityEngine.CanvasGroup>().blocksRaycasts)
            throw new System.Exception("Tile announcement theme/content mismatch.");
        type.GetMethod("CompletePresentation", flags).Invoke(window, null);
        var pool = (System.Collections.IList)type.GetField("_pooledViews", flags).GetValue(window);
        if (view.gameObject.activeSelf || pool.Count != 0)
            throw new System.Exception("Tile view must be hidden and kept outside the normal card pool.");
    }
    return "PASS: draw/wild/movement titles, descriptions, dark theme, input pass-through, completion cleanup and card pool isolation.";
}
finally { UnityEngine.Object.DestroyImmediate(host); }
