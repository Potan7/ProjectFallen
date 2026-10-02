// unity command eval_file --file Tests/UnityChecks/PersistentEffects.cs
void Check(bool condition, string message)
{
    if (!condition) throw new System.Exception(message);
}
var effects = new System.Collections.Generic.List<Runtime.Game.Serialization.PersistentCardEffectState>();
var phase3 = new Runtime.Game.GameFlow.MovementRangeEffectService();
int updates = 0;
phase3.Changed += () => updates++;
phase3.Add("core:popstar", 0, 3, 2);
phase3.CollectPersistentEffects(effects);
Check(effects.Count == 1 && effects[0].RemainingTurns == 2 && effects[0].BlockRadius == 3,
    "Popstar must expose its server lifetime and block radius.");
for (int position = 0; position < 52; position++)
    Check(effects[0].ContainsPosition(10, position) == (position >= 7 && position <= 13),
        "Range boundary differs from the server's block rule.");
Check(!effects[0].ContainsPosition(0, 51), "Range must not wrap from start to finish.");
phase3.ProcessTurnStarted(1);
Check(updates == 1, "Other players' turns must not consume Popstar.");
phase3.ProcessTurnStarted(0);
effects.Clear(); phase3.CollectPersistentEffects(effects);
Check(effects.Count == 1 && effects[0].RemainingTurns == 1, "First caster turn must update the display.");
phase3.Add("core:popstar", 0, 3, 2);
effects.Clear(); phase3.CollectPersistentEffects(effects);
Check(effects.Count == 1 && effects[0].RemainingTurns == 2, "Reapplication must refresh, not duplicate, Popstar.");
phase3.ProcessTurnStarted(0); phase3.ProcessTurnStarted(0);
effects.Clear(); phase3.CollectPersistentEffects(effects);
Check(effects.Count == 0, "Expired Popstar must remove its range and card.");
phase3.Add("core:popstar", 0, 3, 2); phase3.Add("core:popstar", 1, 3, 2); phase3.Clear();
effects.Clear(); phase3.CollectPersistentEffects(effects);
Check(effects.Count == 0, "Reset must remove every persistent effect.");

var phase2 = new Runtime.Game.Card.Phase2CardStateService();
phase2.ArmCantGo(0, 2);
phase2.ArmGamble(1, 3, 6);
phase2.CollectPersistentEffects(effects);
Check(effects.Count == 2 && effects[0].TargetPlayerId == 2 && effects[1].Prediction == 6,
    "Delayed effects must expose the correct target and prediction.");
phase2.ProcessTurnStart(0, out _); phase2.ProcessTurnStart(0, out _);
effects.Clear(); phase2.CollectPersistentEffects(effects);
Check(effects[0].RemainingTurns == 0, "CantGo must remain visible until it activates.");
phase2.ProcessTurnStart(0, out _);
var gambles = new System.Collections.Generic.List<Runtime.Game.Card.GambleState>();
phase2.CollectGamblesForRoll(3, gambles);
effects.Clear(); phase2.CollectPersistentEffects(effects);
Check(effects.Count == 0 && gambles.Count == 1, "Consumed effects must leave the public snapshot.");

var uiState = new Runtime.Game.UI.GamePlay.GameUIState();
var bridge = new Runtime.Game.Network.NetworkGameStateBridge(uiState, null, null, null, null, null);
bridge.ApplyPersistentEffects(new[] { new Runtime.Game.Serialization.PersistentCardEffectState
{
    SourceNamespaceId = "core:popstar", Kind = Runtime.Game.Serialization.PersistentCardEffectKind.MovementRange, PlayerId = 0, BlockRadius = 3, RemainingTurns = 2,
} });
Check(uiState.PersistentEffects.Count == 1, "Snapshot must be kept before UI creation.");
bridge.ApplyPersistentEffects(System.Array.Empty<Runtime.Game.Serialization.PersistentCardEffectState>());
Check(uiState.PersistentEffects.Count == 0, "Empty snapshot must clear stale client effects.");

var assembly = typeof(Runtime.Game.Serialization.PersistentCardEffectState).Assembly;
foreach (string type in new[] { "GeneratedWriters___Internal", "GeneratedReaders___Internal" })
    assembly.GetType("FishNet.Serializing.Generated." + type).GetMethod("InitializeOnce",
        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, null);
var snapshot = new[] { new Runtime.Game.Serialization.PersistentCardEffectState
{
    SourceNamespaceId = "core:popstar", Kind = Runtime.Game.Serialization.PersistentCardEffectKind.MovementRange,
    PlayerId = 0, TargetPlayerId = 2, RemainingTurns = 2, BlockRadius = 3, Prediction = 6,
} };
var writer = FishNet.Serializing.WriterPool.Retrieve();
try
{
    writer.Write(snapshot);
    var reader = FishNet.Serializing.ReaderPool.Retrieve(writer.GetArraySegment(), null);
    try
    {
        var decoded = reader.Read<Runtime.Game.Serialization.PersistentCardEffectState[]>();
        Check(decoded.Length == 1 && decoded[0].Kind == snapshot[0].Kind && decoded[0].PlayerId == 0 &&
            decoded[0].RemainingTurns == 2 && decoded[0].BlockRadius == 3 &&
            decoded[0].TargetPlayerId == 2 && decoded[0].Prediction == 6,
            "FishNet must preserve every public snapshot field.");
    }
    finally { reader.Store(); }
}
finally { writer.Store(); }

foreach (string path in new[] { "Assets/Prefabs/Player/PlayerPiece.prefab", "Assets/Prefabs/TilePrefab.prefab" })
{
    var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
    var component = path.Contains("PlayerPiece")
        ? (UnityEngine.Component)prefab.GetComponent<Runtime.Game.Presentation.PlayerPiece.PlayerPieceView>()
        : prefab.GetComponent<Runtime.Game.Board.TileObject>();
    var serialized = new UnityEditor.SerializedObject(component);
    foreach (string field in path.Contains("PlayerPiece")
        ? new[] { "rangeEffectCasterIndicator", "rangeEffectTargetIndicator" }
        : new[] { "effectRangeIndicator" })
    {
        var indicator = (UnityEngine.GameObject)serialized.FindProperty(field).objectReferenceValue;
        Check(indicator != null && !indicator.activeSelf, "Indicator must be assigned and hidden by default.");
        Check(indicator.GetComponentsInChildren<UnityEngine.Collider>(true).Length == 0, "Indicator must not intercept clicks.");
        Check(indicator.GetComponent<UnityEngine.MeshFilter>().sharedMesh.normals[0].y > 0,
            "Range indicators must face the camera above the board.");
    }
}

var root = new UnityEngine.GameObject("Persistent effect range check");
root.SetActive(false);
try
{
    var board = root.AddComponent<Runtime.Game.Board.BoardGeneratorView>();
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var piecePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Presentation.PlayerPiece.PlayerPieceView>("Assets/Prefabs/Player/PlayerPiece.prefab");
    var tilePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Board.TileObject>("Assets/Prefabs/TilePrefab.prefab");
    var caster = UnityEngine.Object.Instantiate(piecePrefab, root.transform);
    var target = UnityEngine.Object.Instantiate(piecePrefab, root.transform);
    caster.GetType().GetProperty("VisualTilePosition").SetValue(caster, 13f);
    target.GetType().GetProperty("VisualTilePosition").SetValue(target, 16f);
    board.PlayerBoardInfos.Add(0, new Runtime.Game.Board.PlayerBoardInfo { PlayerId = 0, PlayerPiece = caster });
    board.PlayerBoardInfos.Add(1, new Runtime.Game.Board.PlayerBoardInfo { PlayerId = 1, PlayerPiece = target });
    var tiles = new Runtime.Game.Board.TileObject[3];
    for (int i = 0; i < tiles.Length; i++)
    {
        tiles[i] = UnityEngine.Object.Instantiate(tilePrefab, root.transform);
        tiles[i].Initialize(0, new[] { 10, 16, 17 }[i], null, null, null, null);
    }
    board.GetType().GetField("_tileObjects", flags).SetValue(board, tiles);
    board.GetType().GetField("_gameUIState", flags).SetValue(board, uiState);
    bridge.ApplyPersistentEffects(snapshot);
    var refresh = board.GetType().GetMethod("LateUpdate", flags);
    refresh.Invoke(board, null);
    bool Visible(UnityEngine.Component view, string field) =>
        ((UnityEngine.GameObject)view.GetType().GetField(field, flags).GetValue(view)).activeSelf;
    Check(Visible(caster, "rangeEffectCasterIndicator") && !Visible(caster, "rangeEffectTargetIndicator"),
        "Caster must have its own marker and must not be marked as its own victim.");
    Check(Visible(target, "rangeEffectTargetIndicator"), "Other pawn exactly three blocks away must be marked.");
    Check(Visible(tiles[0], "effectRangeIndicator") && Visible(tiles[1], "effectRangeIndicator") &&
        !Visible(tiles[2], "effectRangeIndicator"), "Tile outlines must include both boundaries and exclude the next block.");
    caster.GetType().GetProperty("VisualTilePosition").SetValue(caster, 12f);
    refresh.Invoke(board, null);
    Check(!Visible(target, "rangeEffectTargetIndicator"), "Leaving the range must remove the affected marker.");
    bridge.ApplyPersistentEffects(System.Array.Empty<Runtime.Game.Serialization.PersistentCardEffectState>());
    refresh.Invoke(board, null);
    Check(!Visible(caster, "rangeEffectCasterIndicator") && !Visible(tiles[0], "effectRangeIndicator"),
        "Expiration must clear every map and pawn indicator.");
}
finally { UnityEngine.Object.DestroyImmediate(root); }

var tooltipRoot = new UnityEngine.GameObject("Public effect tooltip check");
tooltipRoot.SetActive(false);
try
{
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var gameView = tooltipRoot.AddComponent<Runtime.Game.UI.GamePlay.GameUIView>();
    T Element<T>(string name) where T : UnityEngine.Component
    {
        var child = new UnityEngine.GameObject(name, typeof(UnityEngine.RectTransform));
        child.transform.SetParent(tooltipRoot.transform, false);
        return child.AddComponent<T>();
    }
    var title = Element<TMPro.TextMeshProUGUI>("Title");
    var description = Element<TMPro.TextMeshProUGUI>("Description");
    gameView.GetType().GetField("trapTooltipRoot", flags).SetValue(gameView, tooltipRoot);
    gameView.GetType().GetField("trapTooltipTitleText", flags).SetValue(gameView, title);
    gameView.GetType().GetField("trapTooltipDescriptionText", flags).SetValue(gameView, description);
    gameView.GetType().GetField("trapTooltipCardImage", flags).SetValue(gameView, Element<UnityEngine.UI.Image>("Card"));
    var database = new Runtime.Game.Card.CardDatabase();
    var cards = (System.Collections.Generic.Dictionary<string, Runtime.Game.Card.CardData>)database.GetType().GetField("_cardDataDict", flags).GetValue(database);
    cards.Add("core:popstar", new Runtime.Game.Card.CardData { namespaceId = "core:popstar", cardName = "팝스타!", cardDescription = "앞뒤 3칸", cardDetailedDescription = "범위 안의 말을 끌고 갑니다." });
    gameView.ConstructTrapTooltip(database, null, null);
    // 로컬 소유자가 없는 화면에서도 공개 효과의 상세 정보를 볼 수 있어야 합니다.
    gameView.ShowTrapDetail(new Runtime.Game.UI.GamePlay.TrapCardDisplayData(-2000000, 1, "core:popstar", true, "남은 턴: 2"));
    Check(title.text == "팝스타!" && description.text.Contains("남은 턴: 2"), "Other players must see effect identity and remaining duration.");
    // 기존 함정은 같은 카드 ID가 있더라도 소유자가 아니면 공개하지 않습니다.
    gameView.ShowTrapDetail(new Runtime.Game.UI.GamePlay.TrapCardDisplayData(1, 1, "core:popstar"));
    Check(title.text == "설치된 함정카드" && !description.text.Contains("앞뒤 3칸"), "Persistent UI must not reveal another player's trap.");
}
finally { UnityEngine.Object.DestroyImmediate(tooltipRoot); }
return "PASS: Popstar lifecycle/reapplication, block boundaries, delayed effects, FishNet serialization round trip, client snapshot replacement, prefab references and click safety.";
