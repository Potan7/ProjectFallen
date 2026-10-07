// Run in Edit Mode with GameScene open: unity command eval_file Tests/UnityChecks/GameChatFade.cs
if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run in Edit Mode.");
void Check(bool condition, string message) { if (!condition) throw new System.Exception(message); }
var chat = UnityEngine.Object.FindFirstObjectByType<Runtime.Game.UI.GamePlay.GameChatController>(UnityEngine.FindObjectsInactive.Include);
Check(chat != null, "Open GameScene.");
var data = new UnityEditor.SerializedObject(chat);
var panel = (UnityEngine.CanvasGroup)data.FindProperty("messagePanel").objectReferenceValue;
var view = (Runtime.Shared.Chat.ChatView)data.FindProperty("chatView").objectReferenceValue;
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var visible = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetField("_messagesVisible", flags);
var setVisible = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetMethod("SetMessagesVisible", flags);
var updateFade = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetMethod("UpdateFade", flags);
var backgroundHover = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetMethod("SetBackgroundHovered", flags);
var backgrounds = (UnityEngine.UI.Image[])typeof(Runtime.Game.UI.GamePlay.GameChatController).GetField("messageBackgrounds", flags).GetValue(chat);
var originalBackgroundColors = backgrounds.Select(b => b.color).ToArray();
float duration = data.FindProperty("fadeDuration").floatValue;
bool originalActive = panel.gameObject.activeSelf;
var deadline = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetField("_visibleUntil", flags);
var originalDeadline = deadline.GetValue(chat);
float originalAlpha = panel.alpha;
bool originalTarget = (bool)visible.GetValue(chat);
bool originalInteractable = panel.interactable;
bool originalRaycasts = panel.blocksRaycasts;
try
{
    typeof(Runtime.Game.UI.GamePlay.GameChatController).GetMethod("ShowMessages", flags).Invoke(chat, null);
    Check(System.Math.Abs((double)deadline.GetValue(chat) - UnityEngine.Time.unscaledTimeAsDouble - 5) < 0.02, "New messages must use a five-second visibility deadline.");
    panel.alpha = 0;
    setVisible.Invoke(chat, new object[] { true });
    Check(panel.alpha == 0, "Showing must not jump to opaque.");
    updateFade.Invoke(chat, new object[] { duration / 2 });
    Check(UnityEngine.Mathf.Abs(panel.alpha - 0.5f) < 0.01f, "Fade-in must reach intermediate opacity.");
    updateFade.Invoke(chat, new object[] { duration / 2 });
    Check(panel.alpha == 1, "Fade-in must finish at full text opacity.");
    setVisible.Invoke(chat, new object[] { false });
    Check(panel.alpha == 1 && !panel.blocksRaycasts, "Fade-out must not jump or block the board.");
    updateFade.Invoke(chat, new object[] { duration / 2 });
    Check(UnityEngine.Mathf.Abs(panel.alpha - 0.5f) < 0.01f, "Fade-out must reach intermediate opacity.");
    setVisible.Invoke(chat, new object[] { true });
    updateFade.Invoke(chat, new object[] { duration / 4 });
    Check(UnityEngine.Mathf.Abs(panel.alpha - 0.75f) < 0.01f, "Reversing visibility must continue smoothly.");
    setVisible.Invoke(chat, new object[] { false });
    updateFade.Invoke(chat, new object[] { duration });
    Check(panel.alpha == 0 && !panel.gameObject.activeSelf, "Fade-out must hide the entire window at zero.");
    setVisible.Invoke(chat, new object[] { true });
    Check(panel.gameObject.activeSelf && panel.alpha == 0, "A new message or hover must reactivate the window before fading in.");
    var background = panel.GetComponent<UnityEngine.UI.Image>().color;
    Check(background.a > 0 && background.a < 1 && background.b > 0.5f, "Panel background must be brighter and translucent.");
    var vd = new UnityEditor.SerializedObject(view);
    var body = (TMPro.TMP_Text)vd.FindProperty("chatContentText").objectReferenceValue;
    Check(body.color == UnityEngine.Color.black && view.InputField.textComponent.color == UnityEngine.Color.black, "Chat and input text must be black.");
    backgroundHover.Invoke(chat, new object[] { true });
    Check(backgrounds.Length > 0 && backgrounds.All(b => b.color.a == 1f), "Hovered backgrounds must be fully opaque.");
    backgroundHover.Invoke(chat, new object[] { false });
    float baseOpacity = data.FindProperty("backgroundOpacity").floatValue;
    Check(backgrounds.All(b => UnityEngine.Mathf.Abs(b.color.a - baseOpacity) < 0.001f), "Leaving hover must restore translucent backgrounds.");
}
finally
{
    deadline.SetValue(chat, originalDeadline);
    visible.SetValue(chat, originalTarget);
    panel.alpha = originalAlpha;
    panel.interactable = originalInteractable;
    panel.blocksRaycasts = originalRaycasts;
    panel.gameObject.SetActive(originalActive);
    for (int i = 0; i < backgrounds.Length; i++) backgrounds[i].color = originalBackgroundColors[i];
}
return "PASS: translucent bright background, opaque text, fade-in/out endpoints and smooth reversal.";
