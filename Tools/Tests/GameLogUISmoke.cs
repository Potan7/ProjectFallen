using System;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Runtime.Game.UI.GamePlay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Unity CLI: command script run Tools/Tests/GameLogUISmoke.cs (Play Mode).
public static class GameLogUISmoke
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var original = UnityEngine.Object.FindFirstObjectByType<GameLogWindowView>();
        var view = UnityEngine.Object.Instantiate(original, original.transform.parent);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        object Field(string name) => typeof(GameLogWindowView).GetField(name, flags).GetValue(view);
        var window = (GameObject)Field("window");
        var label = (TextMeshProUGUI)Field("logText");
        var scroll = (ScrollRect)Field("scrollRect");
        var latest = (Button)Field("latestButton");
        var latestText = (TextMeshProUGUI)Field("latestButtonText");
        var group = (CanvasGroup)Field("windowGroup");
        float timeScale = Time.timeScale;
        try
        {
            Check(!window.activeSelf, "Log window must start closed.");
            view.Append(null);
            view.Append("   ");
            Check((int)Field("_recordCount") == 0, "Blank messages were recorded.");
            var messages = new[] {
                "[턴 시작] 민트 (P1)의 턴이 시작되었습니다.",
                "[카드 획득] 민트 (P1)이(가) 카드 1장을 획득했습니다.",
                "[카드 사용] 민트 (P1) - 한 걸음 더 → 코랄 (P2)\n효과: 앞으로 3칸 이동합니다.\n최종 결과: 한 걸음 더 적용",
                "[주사위] 민트 (P1) → 5",
                "[이동] 민트 (P1): 3번 칸 → 8번 칸",
                "[함정 발동] 코랄 (P2)의 함정이 발동했습니다.\n효과: 뒤로 2칸 이동합니다." };
            for (int i = 0; i < 30; i++) view.Append(messages[i % messages.Length]);
            Check((int)Field("_recordCount") == 30 && label.text.Contains("<color=#7DDDD4>"), "Counts or event colors were lost.");
            view.Append("[카드 사용] <color=red><size=1000>플레이어</size></color> → 테스트");
            Check(!label.text.Contains("<size=1000>") && label.text.Contains("<noparse><</noparse>size=1000>"), "Player text injected TMP formatting.");
            Time.timeScale = 0f;
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            view.Open();
            await UniTask.Delay(300, ignoreTimeScale: true);
            label.ForceMeshUpdate();
            Check(label.GetParsedText().Contains("<size=1000>"), "Literal angle brackets in player text were lost.");
            Check(window.activeSelf && group.alpha > 0.99f && scroll.verticalNormalizedPosition < 0.01f, "Opening did not fade in at the latest record.");
            Check(scroll.content.rect.height > scroll.viewport.rect.height, "Long history did not create scrollable content.");
            scroll.verticalNormalizedPosition = 0.6f;
            await UniTask.DelayFrame(2);
            Vector2 position = scroll.content.anchoredPosition;
            view.Append("[주사위] 코랄 (P2) → 6");
            view.Append("[이동] 코랄 (P2): 8번 칸 → 14번 칸");
            Canvas.ForceUpdateCanvases();
            await UniTask.DelayFrame(2);
            Check(Vector2.Distance(position, scroll.content.anchoredPosition) < 0.5f, "New logs interrupted reading older records.");
            Check(latest.gameObject.activeSelf && latestText.text.Contains("2개"), "New-record notification was not shown.");
            ScreenCapture.CaptureScreenshot("Temp/game-log-reading-preview.png");
            await UniTask.DelayFrame(2);
            latest.onClick.Invoke();
            Check(scroll.verticalNormalizedPosition < 0.01f && !latest.gameObject.activeSelf && (int)Field("_unreadCount") == 0,
                "Latest-record button did not clear its notification and scroll to the bottom.");
            Check(view.TryClose() && !view.TryClose() && !window.activeSelf, "Closing/Escape close state failed.");
            view.Append("[게임 종료] 민트 (P1) 승리");
            view.Open();
            await UniTask.Delay(250, ignoreTimeScale: true);
            ScreenCapture.CaptureScreenshot("Temp/game-log-preview.png");
            await UniTask.DelayFrame(2);
            Check((int)Field("_recordCount") == 34 && (int)Field("_unreadCount") == 0, "Reopening lost history or kept stale unread state.");
            view.TryClose();
            view.Open();
            view.TryClose();
            await UniTask.Delay(250, ignoreTimeScale: true);
            Check(!window.activeSelf && group.alpha == 1f, "Interrupted opening left stale UI animation.");
            return "PASS: event styling/counts, safe text formatting, paused-time opening, long-history scrolling, preserved reading position, new-record jump, close/reopen and interrupted animation cleanup.";
        }
        finally
        {
            Time.timeScale = timeScale;
            UnityEngine.Object.Destroy(view.gameObject);
        }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
