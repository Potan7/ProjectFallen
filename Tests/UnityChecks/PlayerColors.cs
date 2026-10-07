// Run in Edit Mode with LobbyScene open.
if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run in Edit Mode.");
void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
Check(Runtime.Shared.PlayerColors.Count == 16, "Exactly 16 selectable colors are required.");
var unique = new System.Collections.Generic.HashSet<string>();
for (int i = 0; i < 16; i++)
{
    var color = Runtime.Shared.PlayerColors.GetColor(i);
    Check(unique.Add(UnityEngine.ColorUtility.ToHtmlStringRGB(color)), "Palette colors must be distinct.");
    Check(Runtime.Shared.PlayerColors.IndexOf(color) == i && !string.IsNullOrWhiteSpace(Runtime.Shared.PlayerColors.GetName(i)), "Every color needs a stable index and name.");
}
Check(!Runtime.Shared.PlayerColors.IsValidIndex(-1) && !Runtime.Shared.PlayerColors.IsValidIndex(16), "Out-of-range colors must be rejected.");
var scope = UnityEngine.Object.FindFirstObjectByType<Runtime.DI.LobbyLifetimeScope>(UnityEngine.FindObjectsInactive.Include);
var sd = new UnityEditor.SerializedObject(scope);
var picker = (Runtime.Lobby.UI.LobbyColorPicker)sd.FindProperty("colorPicker").objectReferenceValue;
Check(picker != null, "Color picker must be registered in the lobby scope.");
var pd = new UnityEditor.SerializedObject(picker);
Check(pd.FindProperty("colorButtons").arraySize == 16 && pd.FindProperty("colorLabels").arraySize == 16, "All 16 palette buttons must be assigned.");
Check(!((UnityEngine.GameObject)pd.FindProperty("window").objectReferenceValue).activeSelf, "Picker must initially be closed.");
var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/Lobby/PlayerSlot.prefab");
var slotData = new UnityEditor.SerializedObject(prefab.GetComponent<Runtime.Lobby.UI.LobbyPlayerSlot>());
Check(slotData.FindProperty("colorButton").objectReferenceValue != null && slotData.FindProperty("colorButtonText").objectReferenceValue != null, "Slot color button must be wired.");
var lobby = (Runtime.Lobby.LobbyNetworkManager)sd.FindProperty("lobbyNetworkManager").objectReferenceValue;
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sessionField = typeof(Runtime.Lobby.LobbyNetworkManager).GetField("_networkSession", flags);
var registryField = typeof(Runtime.Lobby.LobbyNetworkManager).GetField("_playerControlRegistry", flags);
var launchField = typeof(Runtime.Lobby.LobbyNetworkManager).GetField("_gameLaunchCoordinator", flags);
var originalSession = sessionField.GetValue(lobby); var originalRegistry = registryField.GetValue(lobby); var originalLaunch = launchField.GetValue(lobby);
var originalPlayers = lobby.PlayerInfos.ToArray();
var session = new Runtime.Shared.NetworkSession(); var registry = new Runtime.Shared.PlayerControlRegistry();
var launch = new Runtime.Shared.GameLaunchCoordinator(session, registry);
var apply = typeof(Runtime.Lobby.LobbyNetworkManager).GetMethod("TrySetPlayerColor", flags);
bool Apply(int player, int color) => (bool)apply.Invoke(lobby, new object[] { player, color });
try
{
    sessionField.SetValue(lobby, session); registryField.SetValue(lobby, registry); launchField.SetValue(lobby, launch);
    lobby.PlayerInfos.Clear();
    lobby.PlayerInfos.Add(new Runtime.Shared.LobbyPlayerInfo(7, "나", Runtime.Shared.PlayerColors.GetColor(0)));
    lobby.PlayerInfos.Add(new Runtime.Shared.LobbyPlayerInfo(11, "다른 유저", Runtime.Shared.PlayerColors.GetColor(1)));
    Check(!Apply(7, -1) && !Apply(7, 16) && !Apply(7, 255), "Server must reject invalid palette indices.");
    Check(!Apply(999, 5) && !Apply(7, 1), "Server must reject missing senders and another player's occupied color.");
    Check(Apply(7, 5) && lobby.PlayerInfos[0].PlayerColor == Runtime.Shared.PlayerColors.GetColor(5), "Server must save a valid selection on that player only.");
    Check(lobby.PlayerInfos[1].PlayerColor == Runtime.Shared.PlayerColors.GetColor(1), "Other player colors must remain unchanged.");
    var gamePlayer = new Runtime.Shared.PlayerInfo(lobby.PlayerInfos[0], 0);
    Check(gamePlayer.PlayerColor == Runtime.Shared.PlayerColors.GetColor(5), "Selected color must persist into the game roster.");
    typeof(Runtime.Shared.GameLaunchCoordinator).GetProperty("LaunchState").SetValue(launch, Runtime.Shared.GameLaunchState.LoadingScene);
    Check(!Apply(7, 6), "Server must reject color changes once launch begins.");
}
finally
{
    lobby.PlayerInfos.Clear(); lobby.PlayerInfos.AddRange(originalPlayers);
    sessionField.SetValue(lobby, originalSession); registryField.SetValue(lobby, originalRegistry); launchField.SetValue(lobby, originalLaunch);
}
return "PASS: 16-color palette, UI wiring, invalid/occupied/missing-player rejection, roster persistence and launch lock.";
