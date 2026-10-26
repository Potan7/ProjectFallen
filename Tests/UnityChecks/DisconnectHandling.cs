void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var session = new Runtime.Shared.NetworkSession();
session.RecordConnectionEnd("participant disconnected");
session.RecordConnectionEnd("generic disconnect");
Check(session.ConsumeConnectionEndMessage() == "participant disconnected", "Keep the first, specific disconnect reason.");
Check(session.ConsumeConnectionEndMessage() == null, "Show the notice only once.");
session.PrepareToLeaveRoom();
session.RecordConnectionEnd("generic disconnect");
Check(session.ConsumeConnectionEndMessage() == null, "Voluntary leave must not show an error.");
session.RecordConnectionEnd("next room disconnect");
Check(session.ConsumeConnectionEndMessage() == "next room disconnect", "Voluntary leave must not suppress future errors.");

typeof(Runtime.Shared.NetworkSession).GetMethod("SetPlayerInfos", flags).Invoke(session, new object[] {
    new[] { new Runtime.Shared.PlayerInfo(new Runtime.Shared.LobbyPlayerInfo(7, "Player"), 0) },
    Runtime.Shared.GameSessionMode.Online });
var launchType = typeof(Runtime.Shared.GameLaunchCoordinator);
var stateField = launchType.GetField("<LaunchState>k__BackingField", flags);
var disconnected = launchType.GetMethod("OnRemoteConnectionState", flags);
foreach (var state in new[] {
    Runtime.Shared.GameLaunchState.LoadingScene, Runtime.Shared.GameLaunchState.WaitingForClients,
    Runtime.Shared.GameLaunchState.SpawningPlayers, Runtime.Shared.GameLaunchState.WaitingForRegistry,
    Runtime.Shared.GameLaunchState.Running })
{
    var coordinator = new Runtime.Shared.GameLaunchCoordinator(session, new Runtime.Shared.PlayerControlRegistry());
    stateField.SetValue(coordinator, state);
    disconnected.Invoke(coordinator, new object[] { null, new FishNet.Transporting.RemoteConnectionStateArgs(FishNet.Transporting.RemoteConnectionState.Stopped, 99, 0) });
    Check(coordinator.LaunchState == state, "Ignore connections outside the frozen roster.");
    disconnected.Invoke(coordinator, new object[] { null, new FishNet.Transporting.RemoteConnectionStateArgs(FishNet.Transporting.RemoteConnectionState.Stopped, 7, 0) });
    Check(coordinator.LaunchState == state && session.IsWaitingForReconnect, "Roster disconnect must preserve the match and wait without a deadline.");
    session.CompleteReconnect(7);
    stateField.SetValue(coordinator, Runtime.Shared.GameLaunchState.Lobby);
}

using (var cancellation = new System.Threading.CancellationTokenSource())
{
    var settings = new Runtime.Game.GameFlow.GameSessionSettings(2, 30f, cancellation.Token);
    var responses = new Runtime.Game.Card.CardResponseCoordinator(null, null, null, settings, null, null);
    responses.BeginPendingCardUse(1, new Runtime.Game.Card.CardResponseCoordinator.PendingCardEntry { EntryId = 1 }, 2, true);
    var waiting = responses.WaitForCardResponsesAsync();
    Check(waiting.Status == Cysharp.Threading.Tasks.UniTaskStatus.Pending, "Response window must initially wait.");
    cancellation.Cancel();
    Check(waiting.Status == Cysharp.Threading.Tasks.UniTaskStatus.Canceled, "Scene shutdown must immediately cancel the response wait.");
    bool canceled = false;
    try { waiting.GetAwaiter().GetResult(); } catch (System.OperationCanceledException) { canceled = true; }
    Check(canceled, "Cancellation must stop resolution instead of applying the pending card.");
    responses.EndPendingCardUse();
    Check(!responses.HasPendingCardPlay, "Pending card state must clear.");
}

var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/MainMenu.unity");
try
{
    MainMenuLifetimeScope scope = null;
    foreach (var root in preview.GetRootGameObjects())
        if (root.GetComponentInChildren<MainMenuLifetimeScope>(true) is {} found) scope = found;
    Check(scope != null, "Menu DI scope is missing.");
    var serialized = new UnityEditor.SerializedObject(scope);
    Check(serialized.FindProperty("parentReference.TypeName").stringValue == "Runtime.DI.RootLifeTimeScope", "Menu must use the shared session.");
    Check(serialized.FindProperty("mainMenuManager").objectReferenceValue != null, "Menu manager must be assigned.");
}
finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
var reconnect = new Runtime.Shared.NetworkSession();
typeof(Runtime.Shared.NetworkSession).GetMethod("SetPlayerInfos", flags).Invoke(reconnect, new object[] {
    new[] { new Runtime.Shared.PlayerInfo(7, "A", 0), new Runtime.Shared.PlayerInfo(8, "B", 1) },
    Runtime.Shared.GameSessionMode.Online });
string token = reconnect.IssueReconnectToken(7);
var originalConnection = new FishNet.Connection.NetworkConnection { ClientId = 7 };
var reusedIdConnection = new FishNet.Connection.NetworkConnection { ClientId = 7 };
reconnect.CaptureLaunchConnections(new[] { originalConnection });
Check(reconnect.TryAuthorizeLaunchConnection(originalConnection, out int initialSeat) && initialSeat == 7,
    "The original lobby connection must enter without relying on a saved reconnect token.");
Check(!reconnect.TryAuthorizeLaunchConnection(reusedIdConnection, out _),
    "Reusing a ClientId must not bypass reconnect authentication.");
string tokenB = reconnect.IssueReconnectToken(8);
Check(token.Length == 64 && token != tokenB, "Each seat needs a distinct private token.");
Check(!reconnect.TryBindReconnect(token, 20, out _, out _), "An online seat cannot be taken over.");
Check(reconnect.MarkDisconnected(7) && reconnect.MarkDisconnected(8), "Track multiple disconnected players.");
Check(!reconnect.TryAuthorizeLaunchConnection(originalConnection, out _),
    "Disconnect must revoke initial-entry authorization even if FishNet pools the same connection object.");
double frozenTime = reconnect.GameTime;
System.Threading.Thread.Sleep(40);
Check(reconnect.GameTime == frozenTime, "Gameplay time must stop during an unlimited wait.");
Check(!reconnect.TryBindReconnect(new string('x', 64), 20, out _, out _), "Reject forged credentials.");
Check(reconnect.TryBindReconnect(token, 20, out int seat, out int previous) && seat == 7 && previous == 7, "Reconnect must preserve the logical player ID.");
Check(!reconnect.TryBindReconnect(token, 21, out _, out _), "Reject a second concurrent reclaim of the same seat.");
reconnect.CompleteReconnect(7);
Check(reconnect.IsWaitingForReconnect, "Keep waiting until all missing players return.");
Check(reconnect.TryBindReconnect(tokenB, 22, out _, out _), "A second player can restore their own seat.");
reconnect.CompleteReconnect(8);
Check(!reconnect.IsWaitingForReconnect, "Resume only after all players restore their state.");
var controls = new Runtime.Shared.PlayerControlRegistry(); controls.Configure(reconnect.PlayerInfos);
Check(controls.CanControl(20, 7) && !controls.CanControl(7, 7) && !controls.CanControl(22, 7), "Only the newly authenticated connection controls the restored seat.");
reconnect.ResetReconnectState();
Check(!reconnect.TryBindReconnect(token, 20, out _, out _), "Ended matches must revoke old tokens.");

var gamePreview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/GameScene.unity");
try
{
    Runtime.Game.UI.GamePlay.GameMenuView menu = null;
    foreach (var root in gamePreview.GetRootGameObjects())
        if (root.GetComponentInChildren<Runtime.Game.UI.GamePlay.GameMenuView>(true) is {} found) menu = found;
    Check(menu != null, "Game menu missing.");
    var data = new UnityEditor.SerializedObject(menu);
    Check(data.FindProperty("reconnectWindow").objectReferenceValue != null && data.FindProperty("reconnectText").objectReferenceValue != null && data.FindProperty("cancelReconnectButton").objectReferenceValue != null, "Waiting UI must be wired in the saved scene.");
}
finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(gamePreview); }
return "PASS: unlimited reconnect wait, frozen clock, private-token authentication, duplicate/forged claims, multiple missing players, control rebinding, cancellation and scene UI wiring.";
