using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
using UnityEditor;
using UnityEngine;

// Unity CLI: command run_script --file Tools/Tests/DiceMultipleSmoke.cs (Play Mode).
public static class DiceMultipleSmoke
{
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first.");
        var view = UnityEngine.Object.FindFirstObjectByType<DicePresentationView>(FindObjectsInactive.Include);
        var settings = new SerializedObject(view);
        var original = (Transform)settings.FindProperty("diePivot").objectReferenceValue;
        var floor = (BoxCollider)settings.FindProperty("landingCollider").objectReferenceValue;
        var resultLabel = (TMPro.TMP_Text)settings.FindProperty("resultText").objectReferenceValue;
        var markers = settings.FindProperty("faceMarkers");
        foreach (int[] results in new[] { new[] { 2, 5 }, new[] { 1, 3, 6 }, new[] { 1, 2, 3, 4, 5, 6 } })
        {
            Transform[] displayed = null;
            string error = null;
            int starts = 0, completions = 0, landings = 0;
            void Started(int value)
            {
                starts++;
                displayed ??= original.parent.GetComponentsInChildren<DiceRollContact>()
                    .Select(contact => contact.transform).ToArray();
                if (displayed.Length != results.Length) error = "Wrong displayed dice count.";
            }
            void Landed(int value) => landings++;
            void Completed(int value) => completions++;
            void CheckResults()
            {
                if (displayed == null) { error = "No dice were displayed."; return; }
                for (int i = 0; i < results.Length; i++)
                {
                    var marker = (Transform)markers.GetArrayElementAtIndex(results[i] - 1).objectReferenceValue;
                    Vector3 normal = original.InverseTransformDirection(marker.up);
                    if (Vector3.Dot(displayed[i].rotation * normal, Vector3.up) < 0.999f)
                        error = $"Wrong final face on die {i}.";
                    Bounds bounds = displayed[i].GetComponent<Renderer>().bounds;
                    float surface = floor.transform.TransformPoint(floor.center + Vector3.up * floor.size.y * 0.5f).y;
                    if (Mathf.Abs(bounds.min.y - surface) > 0.04f) error = "A die stopped off the floor.";
                    for (int previous = 0; previous < i; previous++)
                        if (bounds.Intersects(displayed[previous].GetComponent<Renderer>().bounds)) error = "Final dice overlap.";
                }
            }
            view.Started += Started;
            view.Landed += Landed;
            view.Completed += Completed;
            try
            {
                float started = Time.realtimeSinceStartup;
                bool checkedResults = false;
                var play = view.PlayAsync(results);
                while (play.Status == UniTaskStatus.Pending)
                {
                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
                    // Completed 시점에는 카메라 복귀 중 추가 모델이 이미 파괴됩니다.
                    if (!checkedResults && resultLabel.gameObject.activeSelf)
                    {
                        CheckResults();
                        checkedResults = true;
                    }
                }
                await play;
                if (!checkedResults) error = "No settled results were displayed.";
                if (Time.realtimeSinceStartup - started > 6.5f) error = "Presentation exceeded the network deadline.";
                if (starts != results.Length || completions != results.Length || landings != results.Length)
                    error = "Not every die completed its presentation.";
                if (error != null) throw new Exception($"{results.Length} dice: {error}");
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
                if (original.parent.GetComponentsInChildren<DiceRollContact>(true).Length != 1)
                    throw new Exception("Additional dice were not cleaned up.");
            }
            finally
            {
                view.Started -= Started;
                view.Landed -= Landed;
                view.Completed -= Completed;
            }
        }
        await view.AdjustAsync(4);
        var adjusted = (Transform)markers.GetArrayElementAtIndex(3).objectReferenceValue;
        if (Vector3.Dot(adjusted.up, Vector3.up) < 0.999f) throw new Exception("Adjustment after multi-roll failed.");
        return "PASS: 2/3/6 dice displayed together, every result matched, no floating or final overlap, additional models cleaned up; result adjustment still works.";
    }
}
