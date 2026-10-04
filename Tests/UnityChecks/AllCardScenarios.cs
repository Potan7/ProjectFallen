// unity command eval_file --file Tests/UnityChecks/AllCardScenarios.cs
var suite = Newtonsoft.Json.Linq.JObject.Parse(UnityEngine.Resources.Load<UnityEngine.TextAsset>("CardScenarioSuites/all").text);
var names = new System.Collections.Generic.HashSet<string>();
var cards = UnityEditor.AssetDatabase.LoadAssetAtPath<Runtime.Game.Card.CardDataSheet>("Assets/Generated/CardData/core.asset");
foreach (var nameToken in suite["scenarios"])
{
    string name = (string)nameToken;
    if (!names.Add(name)) throw new System.Exception("Duplicate scenario: " + name);
    var asset = UnityEngine.Resources.Load<UnityEngine.TextAsset>("CardScenarios/" + name);
    if (asset == null) throw new System.Exception("Missing scenario: " + name);
    var scenario = Newtonsoft.Json.Linq.JObject.Parse(asset.text);
    if (((Newtonsoft.Json.Linq.JArray)scenario["players"]).Count != 3)
        throw new System.Exception("All scenarios require three players: " + name);
    foreach (var player in scenario["players"])
        foreach (var id in player["hand"])
            if (!cards.cards.Exists(card => card.namespaceId == (string)id))
                throw new System.Exception("Unknown card in " + name + ": " + id);
    if ((int)scenario["expect"]["winnerPlayerId"] >= 0 && name != "phase5_button_win")
        throw new System.Exception("Unexpected early game end: " + name);
}
foreach (string path in UnityEditor.AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/Resources/CardScenarios" }))
{
    string name = System.IO.Path.GetFileNameWithoutExtension(UnityEditor.AssetDatabase.GUIDToAssetPath(path));
    if (!names.Contains(name)) throw new System.Exception("Scenario excluded from all: " + name);
}
if (names.Count != 32 || (string)suite["scenarios"].Last != "phase5_button_win")
    throw new System.Exception("Full suite must include all 32 scenarios and end with button victory.");
return "PASS: all 32 fixtures included once, three-player setup, valid card IDs and final victory ordering.";
