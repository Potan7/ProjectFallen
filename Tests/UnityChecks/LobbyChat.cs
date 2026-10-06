// unity command eval_file Tests/UnityChecks/LobbyChat.cs --project-path <project>
if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run in Edit Mode with LobbyScene open.");
void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
var chat = UnityEngine.Object.FindFirstObjectByType<Runtime.Lobby.UI.LobbyChatManager>(UnityEngine.FindObjectsInactive.Include);
Check(chat != null, "Open LobbyScene before running this check.");
var data = new UnityEditor.SerializedObject(chat);
var text = (TMPro.TextMeshProUGUI)data.FindProperty("chatContentText").objectReferenceValue;
var scroll = (UnityEngine.UI.ScrollRect)data.FindProperty("scrollRect").objectReferenceValue;
var input = (TMPro.TMP_InputField)data.FindProperty("chatInputField").objectReferenceValue;
var unreadButton = (UnityEngine.UI.Button)data.FindProperty("unreadButton").objectReferenceValue;
var unreadText = (TMPro.TMP_Text)data.FindProperty("unreadText").objectReferenceValue;
Check(text != null && scroll != null && input != null && unreadButton != null && unreadText != null, "Chat UI references must be assigned.");
Check(input.characterLimit == Runtime.Lobby.LobbyNetworkManager.MaxChatMessageLength, "Input and server length limits must match.");
Check(!scroll.horizontal && text.richText, "Chat must wrap vertically and support styled headings.");
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var messages = (System.Collections.Generic.Queue<string>)typeof(Runtime.Lobby.UI.LobbyChatManager).GetField("_messages", flags).GetValue(chat);
var builder = (System.Text.StringBuilder)typeof(Runtime.Lobby.UI.LobbyChatManager).GetField("_chatHistory", flags).GetValue(chat);
var unreadCount = typeof(Runtime.Lobby.UI.LobbyChatManager).GetField("_unreadCount", flags);
var jumpToLatest = typeof(Runtime.Lobby.UI.LobbyChatManager).GetMethod("ScrollToLatest", flags);
var scrollChanged = typeof(Runtime.Lobby.UI.LobbyChatManager).GetMethod("OnScrollChanged", flags);
string originalText = text.text;
float originalScroll = scroll.verticalNormalizedPosition;
string originalUnreadText = unreadText.text;
bool originalUnreadActive = unreadButton.gameObject.activeSelf;
try
{
    chat.AddChatMessage("테스트", "<size=200>안녕</size>", true);
    Check(!text.text.Contains("<size=200>") && text.text.Contains("테스트 · 나"), "User markup must remain literal and own messages must be labeled.");
    Check(!text.text.Contains("<size=80%>"), "Timestamps must be removed.");
    chat.AddChatMessage("테스트", "  ");
    Check(messages.Count == 1, "Blank messages must not enter history.");
    int firstOverflow = -1;
    for (int i = 0; i < 110; i++)
    {
        bool previouslyFit = scroll.content.rect.height <= scroll.viewport.rect.height + 1;
        chat.AddChatMessage("유저", "메시지 " + i);
        if (previouslyFit && scroll.content.rect.height > scroll.viewport.rect.height + 1)
        {
            firstOverflow = i;
            Check(scroll.verticalNormalizedPosition <= 0.05f && !unreadButton.gameObject.activeSelf, "First overflow must follow the latest message.");
        }
        Check(scroll.content.rect.height <= scroll.viewport.rect.height + 1 || scroll.verticalNormalizedPosition <= 0.05f, "Messages must follow while reading the bottom.");
    }
    Check(firstOverflow >= 0, "Test must exercise the first overflow.");
    Check(messages.Count == 100 && !text.text.Contains("메시지 0\n") && text.text.Contains("메시지 109"), "History must retain the latest 100 messages.");
    scroll.verticalNormalizedPosition = 1f;
    chat.AddChatMessage("유저", "지난 대화를 읽는 중입니다.");
    Check(scroll.verticalNormalizedPosition > 0.95f, "New messages must not pull readers to the bottom.");
    Check(unreadButton.gameObject.activeSelf && (int)unreadCount.GetValue(chat) == 1, "Unread indicator must show while reading older messages.");
    chat.AddChatMessage("유저", "두 번째 새 메시지");
    Check((int)unreadCount.GetValue(chat) == 2 && unreadText.text.Contains("2"), "Unread count must accumulate.");
    jumpToLatest.Invoke(chat, null);
    Check(scroll.verticalNormalizedPosition <= 0.05f && !unreadButton.gameObject.activeSelf && (int)unreadCount.GetValue(chat) == 0, "Indicator action must scroll down and clear unread state.");
    scroll.verticalNormalizedPosition = 1;
    chat.AddChatMessage("유저", "직접 아래로 스크롤해 확인");
    scroll.verticalNormalizedPosition = 0;
    scrollChanged.Invoke(chat, new object[] { UnityEngine.Vector2.zero });
    Check(!unreadButton.gameObject.activeSelf && (int)unreadCount.GetValue(chat) == 0, "Manual scrolling to the bottom must clear the indicator.");
    UnityEngine.Color[] expectedColors = { UnityEngine.Color.red, UnityEngine.Color.blue, UnityEngine.Color.green, UnityEngine.Color.yellow };
    for (int i = 0; i < expectedColors.Length; i++)
    {
        chat.AddChatMessage("색상 " + i, "게임 말과 동일한 색", i % 2 == 0, expectedColors[i]);
        Check(text.text.Contains("<color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(expectedColors[i]) + "><b>색상 " + i), "Chat names must use game player colors regardless of local ownership.");
    }
    var customColor = new UnityEngine.Color(0.3f, 0.7f, 0.5f);
    var lobbyPlayer = new Runtime.Shared.LobbyPlayerInfo(27, "사용자 지정", UnityEngine.Color.red);
    lobbyPlayer.PlayerColor = customColor;
    var gamePlayer = new Runtime.Shared.PlayerInfo(lobbyPlayer, 3);
    Check(gamePlayer.PlayerColor == customColor, "Lobby-to-game conversion must preserve stored color instead of recomputing it from play order.");
    chat.AddChatMessage(gamePlayer.PlayerName, "저장된 색 사용", true, gamePlayer.PlayerColor);
    Check(text.text.Contains("<color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(customColor) + "><b>사용자 지정"), "Chat must display a custom stored player color.");
}
finally
{
    messages.Clear(); builder.Clear(); text.text = originalText;
    UnityEngine.Canvas.ForceUpdateCanvases();
    scroll.verticalNormalizedPosition = originalScroll;
    unreadCount.SetValue(chat, 0);
    unreadText.text = originalUnreadText;
    unreadButton.gameObject.SetActive(originalUnreadActive);
}
return "PASS: chat wiring, formatting, game player colors, history cap, first overflow, bottom following, reading position, unread count and click/manual clearing.";
