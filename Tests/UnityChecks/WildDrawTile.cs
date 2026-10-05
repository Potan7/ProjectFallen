// unity command eval_file --file Tests/UnityChecks/WildDrawTile.cs
void Check(bool condition, string message)
{
    if (!condition) throw new System.Exception(message);
}
var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Board.BoardMapSettings>("Assets/ScriptableObjects/DefaultBoardMapSettings.asset");
var serialized = new UnityEditor.SerializedObject(settings);
var slots = serialized.FindProperty("slots");
int wildCount = 0;
Runtime.Game.Board.DrawBoardSlotDefinition wildSlot = null;
for (int i = 0; i < slots.arraySize; i++)
{
    var slot = slots.GetArrayElementAtIndex(i);
    if (slot.managedReferenceValue is not Runtime.Game.Board.DrawBoardSlotDefinition ||
        slot.FindPropertyRelative("drawPoolId").stringValue != Runtime.Game.Card.CardPoolIds.WildOnly) continue;
    wildCount++;
    wildSlot = (Runtime.Game.Board.DrawBoardSlotDefinition)slot.managedReferenceValue;
    Check(slot.FindPropertyRelative("drawCount").intValue == 1, "Tile must grant exactly one card.");
    Check(slot.FindPropertyRelative("markerPrefab").objectReferenceValue != null, "Wild tile needs its card marker.");
    Check(slot.FindPropertyRelative("description").stringValue.Contains("와일드"), "Tile announcement must identify its effect.");
}
Check(wildCount == 1, "Default map must contain one wild tile definition.");
Check(settings.WildTileCount == 3, "Default map must place exactly three wild tiles.");
var sheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Card.CardDataSheet>("Assets/Generated/CardData/core.asset");
var wildCards = sheet.cards.FindAll(card => card.pools.Contains(Runtime.Game.Card.CardPoolIds.WildOnly));
Check(wildCards.Count == 3 && wildCards.TrueForAll(card => card.cardType == Runtime.Game.Card.CardType.Wild),
    "Wild pool must contain all three wild cards and no ordinary cards or tokens.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var database = new Runtime.Game.Card.CardDatabase();
var pools = (System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<Runtime.Game.Card.CardData>>)database.GetType().GetField("_cardsByPool", flags).GetValue(database);
pools.Add(Runtime.Game.Card.CardPoolIds.WildOnly, wildCards);
var cards = new Runtime.Game.Card.CardService(database);
for (int i = 0; i < 100; i++)
{
    Check(cards.TryDrawCard(Runtime.Game.Card.CardPoolIds.WildOnly, out string id), "Wild draw failed.");
    Check(wildCards.Exists(card => card.namespaceId == id), "Wild tile drew a card outside its pool.");
}
var random = new System.Random(42);
for (int i = 0; i < 1000; i++)
{
    Check(settings.Select(random) is not Runtime.Game.Board.DrawBoardSlotDefinition draw || !draw.IsWildDraw,
        "Weighted selection must exclude wild tiles regardless of their weight.");
}
var testSettings = UnityEngine.Object.Instantiate(settings);
try
{
    var testData = new UnityEditor.SerializedObject(testSettings);
    foreach (int length in new[] { 8, 52 })
    {
        testData.FindProperty("trackLength").intValue = length;
        foreach (int configuredCount in new[] { 0, 1, 3, 99 })
        {
            testData.FindProperty("wildTileCount").intValue = configuredCount;
            testData.ApplyModifiedPropertiesWithoutUndo();
            int expectedCount = System.Math.Min(configuredCount, testSettings.TrackLength - 2);
            for (int seed = 0; seed < 1000; seed++)
            {
                var board = new Runtime.Game.Board.BoardService(testSettings);
                var peer = new Runtime.Game.Board.BoardService(testSettings);
                board.Initialize(seed);
                peer.Initialize(seed);
                int count = 0;
                int previousWildIndex = 0;
                int minGap = int.MaxValue;
                int maxGap = 0;
                var originalRandom = new System.Random(seed);
                for (int i = 0; i < board.TrackLength; i++)
                {
                    Check(object.ReferenceEquals(board.GetSlot(i), peer.GetSlot(i)), "Same seed must produce the same map on every peer.");
                    var original = testSettings.Select(originalRandom);
                    if (board.GetSlot(i) is Runtime.Game.Board.DrawBoardSlotDefinition draw && draw.IsWildDraw)
                    {
                        Check(i > 0 && i < board.TrackLength - 1, "Wild tiles must exclude start and finish.");
                        int gap = i - previousWildIndex;
                        minGap = System.Math.Min(minGap, gap);
                        maxGap = System.Math.Max(maxGap, gap);
                        previousWildIndex = i;
                        count++;
                    }
                    else
                        Check(object.ReferenceEquals(board.GetSlot(i), original), "Non-wild positions must retain weighted selection.");
                }
                int lastGap = board.TrackLength - 1 - previousWildIndex;
                minGap = System.Math.Min(minGap, lastGap);
                maxGap = System.Math.Max(maxGap, lastGap);
                Check(count == expectedCount, "Map must place exactly the configured wild tile count, clamped to playable positions.");
                Check(maxGap - minGap <= 1, "Wild tiles must be evenly spaced between start and finish.");
            }
        }
    }
}
finally { UnityEngine.Object.DestroyImmediate(testSettings); }
return "PASS: default three wild tiles, exact configured count, even spacing, zero/overflow counts and identical peer maps across 8,000 seed/length/count combinations.";
