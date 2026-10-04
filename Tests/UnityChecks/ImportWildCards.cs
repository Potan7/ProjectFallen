var importer = System.Type.GetType("ProjectFallen.Editor.Card.Import.CardJsonImporter, Assembly-CSharp-Editor");
var report = importer.GetMethod("ImportAll", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public).Invoke(null, null);
if (!(bool)report.GetType().GetProperty("Succeeded").GetValue(report))
    throw new System.Exception(report.ToString());
var sheet = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Card.CardDataSheet>("Assets/Generated/CardData/core.asset");
foreach (string id in new[] { "great_depression", "lawless_zone", "big_red_button", "sick_potato" })
{
    var card = sheet.cards.Find(item => item.namespaceId == "core:" + id);
    if (card == null || card.useEffects.Count != 1)
        throw new System.Exception("Missing imported wild card: " + id);
    if (id == "sick_potato" ? card.pools.Count != 0 : card.pools.Count != 1 || card.pools[0] != "wild_only")
        throw new System.Exception("Wild cards or tokens leaked into ordinary pools: " + id);
}
return "PASS: card pack validation/import, all four rules and wild_only/token pool isolation.";
