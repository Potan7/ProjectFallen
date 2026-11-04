using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Runtime.DI;
using Runtime.Game.Board;
using Runtime.Game.Presentation;
using Runtime.Lobby;
using Runtime.MainMenu;
using Runtime.Shared;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using VContainer;

// Start in Play Mode at MainMenu. Exercises actual generated maps and restores the lobby between maps.
public static class DiceMapSmoke
{
    [Serializable] private class Report
    {
        public string status = "RUNNING";
        public string error;
        public List<string> checks = new();
    }
    private const string Output = "Tools/Tests/Results/DiceMapSmoke.json";
    private static Report _report;
    private static void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        File.WriteAllText(Output, JsonUtility.ToJson(_report, true));
    }
    private static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
    private static async UniTask Wait(Func<bool> ready)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 30;
        while (!ready())
        {
            Assert(Application.isPlaying && Time.realtimeSinceStartupAsDouble < deadline, "Scene/host preparation timed out.");
            await UniTask.Yield();
        }
    }
    public static string Run()
    {
        Assert(Application.isPlaying, "Enter Play Mode at MainMenu first.");
        _report = new Report(); Save();
        RunAsync().Forget();
        return "Started map/dice checks. Poll " + Output;
    }
    private static async UniTaskVoid RunAsync()
    {
        try
        {
            var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
            Assert(menu != null, "Open MainMenu first."); menu.ActionStartHost();
            foreach (int length in new[] { 16, 32, 52, 160 })
            {
                await Wait(() => UnityEngine.Object.FindFirstObjectByType<LobbyNetworkManager>()?.CanAddBot == true);
                var lobby = UnityEngine.Object.FindFirstObjectByType<LobbyNetworkManager>();
                if (lobby.PlayerInfos.Count == 1) lobby.AddBot();
                await Wait(() => lobby.PlayerInfos.Count == 2);
                var rules = RoomSettings.Default; rules.MapLength = length; rules.TurnDrawCount = 0;
                Assert(lobby.ApplyRoomSettings(rules), "Rules rejected."); lobby.ToggleReady();
                await Wait(() => lobby.AreAllPlayersReady);
                Assert(lobby.LoadGameScene(), "Launch rejected.");
                await Wait(() => UnityEngine.Object.FindFirstObjectByType<BoardGeneratorView>()?.IsReady == true);
                var scope = UnityEngine.Object.FindFirstObjectByType<GameLifetimeScope>();
                var view = UnityEngine.Object.FindFirstObjectByType<DicePresentationView>(FindObjectsInactive.Include);
                var settings = new SerializedObject(view);
                var die = (Transform)settings.FindProperty("diePivot").objectReferenceValue;
                var floor = (BoxCollider)settings.FindProperty("landingCollider").objectReferenceValue;
                var tray = (Transform)settings.FindProperty("detachedRollSurface").objectReferenceValue;
                var board = (BoardGeneratorView)settings.FindProperty("boardGenerator").objectReferenceValue;
                var tracker = (CameraTracker)settings.FindProperty("cameraTracker").objectReferenceValue;
                var label = (TMPro.TMP_Text)settings.FindProperty("resultText").objectReferenceValue;
                var trackerSettings = new SerializedObject(tracker);
                var camera = (CinemachineCamera)trackerSettings.FindProperty("cinemachineCamera").objectReferenceValue;
                var follow = camera.GetComponent<CinemachineFollow>();
                var zoomField = typeof(CameraTracker).GetField("_zoomScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                float initialZoom = (float)zoomField.GetValue(tracker);
                Quaternion initialRotation = camera.transform.rotation;
                Vector3 initialOffset = follow.FollowOffset;
                float initialSize = camera.Lens.OrthographicSize;
                int side = 0;
                foreach (int count in length == 16 ? new[] { 1, 3, 6, 6, 6, 6 } : new[] { 1, 3, 6 })
                {
                    if (length == 16 && count == 6)
                    {
                        if (side > 0) tracker.Rotate(90);
                        tracker.Zoom((side % 2 == 0 ? .4f : 3f) / (float)zoomField.GetValue(tracker));
                        side++;
                    }
                    Vector3 offset = follow.FollowOffset;
                    float size = camera.Lens.OrthographicSize;
                    int started = 0, landed = 0;
                    void Started(int result) => started++;
                    void Landed(int result) => landed++;
                    view.Started += Started; view.Landed += Landed;
                    bool inspected = false;
                    string failure = null;
                    try
                    {
                        var play = view.PlayAsync(Enumerable.Range(1, count).ToArray());
                        while (play.Status == UniTaskStatus.Pending)
                        {
                            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
                            if (!label.gameObject.activeSelf) continue;
                            if (inspected) continue;
                            inspected = true; Physics.SyncTransforms();
                            bool detached = view.UsesDetachedRollSurface;
                            if ((length <= 32 && !detached) || (length == 160 && detached)) failure = "Wrong arena selected.";
                            if (tray.gameObject.activeSelf != detached) failure = "Wrong tray visibility.";
                            if (detached && (floor.bounds.min.x <= board.BoardCenter.x + board.FieldSize * .5f ||
                                Mathf.Abs(tray.position.y - floor.bounds.max.y) > .01f)) failure = "Tray overlaps board or floor height differs.";
                            var dice = die.parent.GetComponentsInChildren<DiceRollContact>();
                            if (dice.Length != count) failure = "Wrong dice count.";
                            for (int i = 0; i < dice.Length; i++)
                            {
                                var bounds = dice[i].GetComponent<Renderer>().bounds;
                                if (Mathf.Abs(bounds.min.y - floor.bounds.max.y) > .04f) failure = "Floating die.";
                                var marker = (Transform)settings.FindProperty("faceMarkers").GetArrayElementAtIndex(i).objectReferenceValue;
                                Vector3 normal = die.InverseTransformDirection(marker.up);
                                if (Vector3.Dot(dice[i].transform.rotation * normal, Vector3.up) < .999f) failure = "Wrong face.";
                                for (int corner = 0; corner < 8; corner++)
                                {
                                    Vector3 point = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                                        (corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                                    Vector3 screen = Camera.main.WorldToViewportPoint(point);
                                    if (screen.z <= 0 || screen.x < 0 || screen.x > 1 || screen.y < 0 || screen.y > 1) failure = "Clipped die.";
                                }
                                Vector3 direction = bounds.center - Camera.main.transform.position;
                                if (Physics.Raycast(Camera.main.transform.position, direction.normalized, out var hit, direction.magnitude) &&
                                    hit.collider != dice[i].GetComponent<Collider>()) failure = "Occluded die: " + hit.collider.name;
                                for (int j = 0; j < i; j++)
                                    if (bounds.Intersects(dice[j].GetComponent<Renderer>().bounds)) failure = "Overlapping dice.";
                            }
                            if (length == 16 && count == 6)
                            {
                                Directory.CreateDirectory("Tools/Art/Previews");
                                ScreenCapture.CaptureScreenshot("Tools/Art/Previews/detached-dice-tray.png");
                            }
                        }
                        await play;
                        Assert(inspected && started == count && landed == count, $"Map {length}/{count} dice: presentation skipped.");
                        Assert(failure == null, $"Map {length}/{count} dice: {failure}");
                        Assert(!view.IsPlaying && !view.gameObject.activeSelf, "Presentation did not clean up.");
                        Assert(Vector3.Distance(follow.FollowOffset, offset) < .001f && Mathf.Abs(camera.Lens.OrthographicSize - size) < .001f, "Camera zoom not restored.");
                        await UniTask.Yield();
                        Assert(die.parent.GetComponentsInChildren<DiceRollContact>(true).Length == 1, "Extra dice leaked.");
                        _report.checks.Add($"Map {length}, {count} dice, camera side {Mathf.Max(0, side - 1)}: {(view.UsesDetachedRollSurface ? "detached tray" : "courtyard")}, faces, visibility, landing, camera restoration and cleanup passed."); Save();
                    }
                    finally { view.Started -= Started; view.Landed -= Landed; }
                }
                tracker.Zoom(initialZoom / (float)zoomField.GetValue(tracker));
                camera.transform.rotation = initialRotation;
                follow.FollowOffset = initialOffset;
                camera.Lens.OrthographicSize = initialSize;
                await view.AdjustAsync(4);
                Assert(!view.IsPlaying, "Adjustment did not finish.");
                Assert(scope.Container.Resolve<GameLaunchCoordinator>().TryReturnToLobby(), "Return to lobby failed.");
            }
            _report.status = "PASS"; Save();
        }
        catch (Exception exception)
        {
            _report.status = "FAIL"; _report.error = exception.ToString(); Save();
            UnityEngine.Debug.LogError("Dice map smoke: " + exception);
        }
    }
}
