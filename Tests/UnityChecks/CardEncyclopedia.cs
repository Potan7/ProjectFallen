if (!UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run in Play Mode after opening the card encyclopedia.");
void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
var window = UnityEngine.Object.FindFirstObjectByType<Runtime.Shared.CardEncyclopediaWindow>();
Check(window != null && window.IsOpen, "Open the encyclopedia through the scene button first.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
Check((bool)typeof(Runtime.Shared.CardEncyclopediaWindow).GetField("_isLoaded", flags).GetValue(window), "Wait for card data to load.");
var data = new UnityEditor.SerializedObject(window);
var filters = data.FindProperty("filterButtons");
var scroll = (UnityEngine.UI.ScrollRect)data.FindProperty("cardScroll").objectReferenceValue;
var items = scroll.content.GetComponentsInChildren<Runtime.Shared.CardEncyclopediaItem>(true);
var expected = new System.Collections.Generic.HashSet<string>();
foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:CardDataSheet", new[] { "Assets/Generated/CardData" }))
{
    var sheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Card.CardDataSheet>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
    foreach (var card in sheet.cards) if (card != null && !string.IsNullOrWhiteSpace(card.namespaceId)) expected.Add(card.namespaceId);
}
Check(items.Length == expected.Count && expected.Count > 0, "Every generated card must be displayed exactly once.");
var ids = new System.Collections.Generic.HashSet<string>();
foreach (var item in items) Check(ids.Add(item.Card.namespaceId) && expected.Contains(item.Card.namespaceId), "Duplicate or missing card ID.");
string Snapshot() => string.Join(";", UnityEngine.Object.FindObjectsByType<Runtime.Game.Network.NetworkPlayer>(UnityEngine.FindObjectsSortMode.None)
    .Select(player => player.PlayerId + ":" + player.CurrentPosition.Value + ":" + player.HandCount.Value));
string before = Snapshot();
int sum = 0;
for (int i = 1; i < filters.arraySize; i++)
{
    ((UnityEngine.UI.Button)filters.GetArrayElementAtIndex(i).objectReferenceValue).onClick.Invoke();
    int visible = 0;
    foreach (var item in items)
    {
        Check(item.gameObject.activeSelf == ((int)item.Card.cardType == i - 1), "Type filter displays a wrong card.");
        if (!item.gameObject.activeSelf) continue;
        visible++;
        item.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Check(((TMPro.TMP_Text)data.FindProperty("detailName").objectReferenceValue).text == item.Card.cardName, "Selection must show the selected card's name.");
        string description = ((TMPro.TMP_Text)data.FindProperty("detailDescription").objectReferenceValue).text;
        Check(string.IsNullOrEmpty(item.Card.cardDescription) || description.Contains(item.Card.cardDescription), "Basic description missing.");
        Check(string.IsNullOrWhiteSpace(item.Card.cardDetailedDescription) || description.Contains(item.Card.cardDetailedDescription), "Detailed description missing.");
    }
    sum += visible;
}
Check(sum == expected.Count, "Type groups must cover all cards.");
((UnityEngine.UI.Button)filters.GetArrayElementAtIndex(0).objectReferenceValue).onClick.Invoke();
Check(items.All(item => item.gameObject.activeSelf), "All filter must restore the full list.");
window.Close(); window.Open();
Check(scroll.content.GetComponentsInChildren<Runtime.Shared.CardEncyclopediaItem>(true).Length == items.Length, "Reopening must not duplicate list items.");
Check(Snapshot() == before, "Browsing cards must not change player positions or hands.");
return "PASS: " + expected.Count + " cards, all four type filters, every card detail, reopen without duplicates and no gameplay state changes.";
