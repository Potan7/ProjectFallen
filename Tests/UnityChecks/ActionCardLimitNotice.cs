// Unity CLI: command script eval_file Tests/UnityChecks/ActionCardLimitNotice.cs
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var source = UnityEngine.Resources.FindObjectsOfTypeAll<Runtime.Game.UI.GamePlay.GameUIView>().First(v => v.gameObject.scene.IsValid());
var noticeField = source.GetType().GetField("actionCardLimitNotice", flags);
var sourceNotice = (UnityEngine.GameObject)noticeField.GetValue(source);
if (sourceNotice.activeSelf || sourceNotice.transform.parent.name != "Hand")
    throw new System.Exception("Notice must start hidden above the hand.");
if (UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.RectTransform>().Any(t => t.name == "TurnGuide" && t.gameObject.scene == source.gameObject.scene))
    throw new System.Exception("The old top panel still exists.");
var host = new UnityEngine.GameObject("Action limit check");
host.SetActive(false);
var state = new Runtime.Game.UI.GamePlay.GameUIState();
state.TurnPhase.Value = Runtime.Game.GameFlow.GameTurnPhase.Action;
var local = new Runtime.Game.UI.GamePlay.LocalPlayerContext(null, null);
try
{
    var view = host.AddComponent<Runtime.Game.UI.GamePlay.GameUIView>();
    var notice = UnityEngine.Object.Instantiate(sourceNotice, host.transform);
    noticeField.SetValue(view, notice);
    var activePlayer = (R3.ReactiveProperty<int>)local.GetType().GetField("_activePlayerId", flags).GetValue(local);
    activePlayer.Value = 0;
    var constructor = typeof(Runtime.Game.UI.GamePlay.GameUIPresenter).GetConstructors().Single();
    var arguments = constructor.GetParameters().Select(p => p.ParameterType == view.GetType() ? (object)view :
        p.ParameterType == state.GetType() ? state : p.ParameterType == local.GetType() ? local : null).ToArray();
    var presenter = constructor.Invoke(arguments);
    var refresh = presenter.GetType().GetMethod("RefreshActionCardLimitNotice", flags);
    foreach (var item in new[] {
        new { Turn = 0, Limit = false, Winner = -1, Visible = false },
        new { Turn = 0, Limit = true, Winner = -1, Visible = true },
        new { Turn = 1, Limit = true, Winner = -1, Visible = false },
        new { Turn = 0, Limit = false, Winner = -1, Visible = false },
        new { Turn = 0, Limit = true, Winner = 0, Visible = false },
        new { Turn = -1, Limit = true, Winner = -1, Visible = false } })
    {
        state.CurrentTurnPlayerId.Value = item.Turn;
        state.ActionCardLimitReached.Value = item.Limit;
        state.WinnerPlayerId.Value = item.Winner;
        refresh.Invoke(presenter, null);
        if (notice.activeSelf != item.Visible) throw new System.Exception("Incorrect action limit visibility: " + item);
    }
    var label = notice.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
    state.CurrentTurnPlayerId.Value = 0;
    state.WinnerPlayerId.Value = -1;
    state.ActionCardLimitReached.Value = true;
    var diceRolled = presenter.GetType().GetField("_diceRolled", flags);
    diceRolled.SetValue(presenter, true);
    refresh.Invoke(presenter, null);
    if (notice.activeSelf) throw new System.Exception("Notice must disappear immediately after pressing roll.");
    diceRolled.SetValue(presenter, false);
    state.TurnPhase.Value = Runtime.Game.GameFlow.GameTurnPhase.Dice;
    refresh.Invoke(presenter, null);
    if (notice.activeSelf) throw new System.Exception("Notice must remain hidden during dice presentation/reconnect.");
    state.TurnPhase.Value = Runtime.Game.GameFlow.GameTurnPhase.Movement;
    refresh.Invoke(presenter, null);
    if (notice.activeSelf) throw new System.Exception("Notice must remain hidden during movement.");
    if (label.GetPreferredValues().x > label.rectTransform.rect.width)
        throw new System.Exception("Action limit text exceeds the badge width.");
    return "PASS: top panel removed, hand notice starts hidden, own turn/other turn/limit reset/game end/initial state verified; text fits.";
}
finally
{
    local.Dispose();
    state.CurrentTurnPlayerId.Dispose();
    state.ActionCardLimitReached.Dispose();
    state.WinnerPlayerId.Dispose();
    state.TurnPhase.Dispose();
    UnityEngine.Object.DestroyImmediate(host);
}
