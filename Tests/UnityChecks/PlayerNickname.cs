void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
Check(Runtime.Shared.NetworkSession.NormalizePlayerName("  테스트 유저  ") == "테스트 유저", "Trimmed Korean nickname must be preserved.");
Check(Runtime.Shared.NetworkSession.NormalizePlayerName(" \n\t ") == "", "Blank nickname must use the existing fallback.");
string unsafeName = Runtime.Shared.NetworkSession.NormalizePlayerName("<size=99>\n유저\t");
Check(!unsafeName.Contains('<') && !unsafeName.Contains('>') && !unsafeName.Contains('\n') && !unsafeName.Contains('\t'), "Server normalization must remove TMP markup delimiters and controls.");
Check(Runtime.Shared.NetworkSession.NormalizePlayerName(new string('가', 30)).Length == 20, "Server must limit names independently of UI.");
Check(Runtime.Shared.NetworkSession.NormalizePlayerName(new string('a', 19) + "😀").Length == 19, "Truncation must not leave a partial emoji.");
var info = new Runtime.Shared.PlayerInfo(new Runtime.Shared.LobbyPlayerInfo(7, "테스트 유저"), 0);
Check(info.PlayerName == "테스트 유저" && info.PlayerId == 7, "Nickname must carry from lobby into game roster.");
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
try
{
    Runtime.MainMenu.MainMenuUIManager manager = null;
    foreach (var root in scene.GetRootGameObjects())
        if (root.GetComponentInChildren<Runtime.MainMenu.MainMenuUIManager>(true) is {} found) manager = found;
    Check(manager != null, "Menu manager is missing.");
    var data = new UnityEditor.SerializedObject(manager);
    var input = (TMPro.TMP_InputField)data.FindProperty("nicknameInput").objectReferenceValue;
    var ip = (TMPro.TMP_InputField)data.FindProperty("serverAddressInput").objectReferenceValue;
    Check(input != null && input != ip && input.gameObject.activeSelf, "Nickname input must be saved and assigned separately from IP.");
    Check(input.characterLimit == 20 && input.lineType == TMPro.TMP_InputField.LineType.SingleLine, "Nickname UI constraints must match server validation.");
    Check(((TMPro.TMP_Text)input.placeholder).text == "Nickname", "Input must identify the nickname field.");
    Check(UnityEngine.Mathf.Abs(((UnityEngine.RectTransform)input.transform).anchoredPosition.y - ((UnityEngine.RectTransform)ip.transform).anchoredPosition.y) >= 80, "Input fields must not overlap.");
}
finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
return "PASS: nickname UI wiring, Korean/blank/long/markup/emoji validation and lobby-to-game name propagation.";
