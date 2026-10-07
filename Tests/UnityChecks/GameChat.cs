// Run with a local host in GameScene: unity command eval_file Tests/UnityChecks/GameChat.cs
if (!UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run with a local host in GameScene.");
void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
var controller = UnityEngine.Object.FindFirstObjectByType<Runtime.Game.UI.GamePlay.GameChatController>();
Check(controller != null, "Game chat controller is missing.");
var scope = UnityEngine.Object.FindFirstObjectByType<Runtime.DI.GameLifetimeScope>();
var transport = (Runtime.Shared.Chat.ChatNetworkManager)scope.Container.Resolve(typeof(Runtime.Shared.Chat.ChatNetworkManager));
Check(transport.IsClientInitialized && transport.IsServerInitialized, "Run on a local host.");
var inputSystem = (Runtime.Shared.Input.InputSystemManager)scope.Container.Resolve(typeof(Runtime.Shared.Input.InputSystemManager));
var data = new UnityEditor.SerializedObject(controller);
var view = (Runtime.Shared.Chat.ChatView)data.FindProperty("chatView").objectReferenceValue;
var group = (UnityEngine.CanvasGroup)data.FindProperty("messagePanel").objectReferenceValue;
var region = (UnityEngine.RectTransform)data.FindProperty("hoverRegion").objectReferenceValue;
var canvas = (UnityEngine.Canvas)data.FindProperty("canvas").objectReferenceValue;
var field = view.InputField;
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var actions = (InputSystem_Actions)typeof(Runtime.Shared.Input.InputSystemManager).GetField("_inputActions", flags).GetValue(inputSystem);
var mouse = (R3.ReactiveProperty<UnityEngine.Vector2>)typeof(Runtime.Shared.Input.InputSystemManager).GetField("_mousePosition", flags).GetValue(inputSystem);
var update = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetMethod("Update", flags);
var deadline = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetField("_visibleUntil", flags);
var visibilityTarget = typeof(Runtime.Game.UI.GamePlay.GameChatController).GetField("_messagesVisible", flags);
var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
var bar = (UnityEngine.GameObject)data.FindProperty("inputBar").objectReferenceValue;
var scrollArea = (UnityEngine.RectTransform)data.FindProperty("messageScroll").objectReferenceValue;
Check(bar.transform.IsChildOf(group.transform), "Input bar must be inside the message panel.");
Check(!bar.activeSelf && group.alpha == 0 && !group.gameObject.activeSelf, "Game chat must start fully hidden.");
float collapsedBottom = scrollArea.offsetMin.y;
string originalDraft = field.text;
var originalMouse = mouse.Value;
int menuEvents = 0;
var menuSubscription = R3.ObservableSubscribeExtensions.Subscribe(inputSystem.OnMenuPressed, _ => menuEvents++);
bool sent = false;
try
{
    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.T));
    UnityEngine.InputSystem.InputSystem.Update();
    Check(controller.IsEditing && inputSystem.IsChatInputActive && field.gameObject.activeInHierarchy, "Player/Chat must open the input bar.");
    Check(scrollArea.offsetMin.y > collapsedBottom, "Opening input must reserve footer space inside chat.");
    Check(!actions.Player.enabled && actions.UI.enabled && keyboard.enabled, "Only gameplay keys must be locked while typing.");
    field.SetTextWithoutNotify("ESC 초안 보존");
    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
    UnityEngine.InputSystem.InputSystem.Update();
    update.Invoke(controller, null);
    Check(!controller.IsEditing && !inputSystem.IsChatInputActive && actions.Player.enabled, "ESC must close chat and restore gameplay keys.");
    Check(UnityEngine.Mathf.Abs(scrollArea.offsetMin.y - collapsedBottom) < 0.1f, "Closing input must restore the message viewport.");
    Check(field.text == "ESC 초안 보존" && menuEvents == 0, "ESC must preserve draft without opening the game menu.");
    controller.OpenInput();
    Check(field.text == "ESC 초안 보존", "Reopening chat must retain the draft.");
    mouse.Value = UnityEngine.Vector2.zero;
    view.AddChatMessage("확인", "표시 타이머 검증", false, UnityEngine.Color.cyan);
    Check((bool)visibilityTarget.GetValue(controller) && (double)deadline.GetValue(controller) >= UnityEngine.Time.unscaledTimeAsDouble + 4.9, "A message must show the window for 5 seconds.");
    controller.CloseInput();
    deadline.SetValue(controller, UnityEngine.Time.unscaledTimeAsDouble - 1);
    update.Invoke(controller, null);
    Check(!(bool)visibilityTarget.GetValue(controller) && !group.blocksRaycasts, "Expired messages must hide and stop blocking the board.");
    mouse.Value = UnityEngine.RectTransformUtility.WorldToScreenPoint(canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, region.TransformPoint(region.rect.center));
    update.Invoke(controller, null);
    Check((bool)visibilityTarget.GetValue(controller) && group.blocksRaycasts, "Hovering over the hidden area must reveal chat.");
    mouse.Value = UnityEngine.Vector2.zero;
    controller.OpenInput();
    field.SetTextWithoutNotify("게임 채팅 송수신 검증");
    field.onSubmit.Invoke(field.text);
    sent = !controller.IsEditing && field.text.Length == 0;
    Check(sent, "Enter must request transmission, clear the sent draft and close input.");
}
finally
{
    controller.CloseInput();
    mouse.Value = originalMouse;
    field.SetTextWithoutNotify(originalDraft);
    menuSubscription.Dispose();
    UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
}
return "PASS: T action, typing lock, ESC draft/menu isolation, reopening, 5-second timer, hidden hover and Enter transmission. Confirm RPC echo after a network tick.";
