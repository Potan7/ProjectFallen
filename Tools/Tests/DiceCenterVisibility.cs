using System;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Runtime.Game.Presentation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

// Run with Unity CLI: command script run Tools/Tests/DiceCenterVisibility.cs (Play Mode).
public static class DiceCenterVisibility
{
    public static async Task<string> Run()
    {
        var view = UnityEngine.Object.FindFirstObjectByType<DicePresentationView>(FindObjectsInactive.Include);
        var settings = new SerializedObject(view);
        var die = (Transform)settings.FindProperty("diePivot").objectReferenceValue;
        var label = (TMPro.TMP_Text)settings.FindProperty("resultText").objectReferenceValue;
        var tracker = (CameraTracker)settings.FindProperty("cameraTracker").objectReferenceValue;
        var trackerSettings = new SerializedObject(tracker);
        var camera = (CinemachineCamera)trackerSettings.FindProperty("cinemachineCamera").objectReferenceValue;
        var follow = camera.GetComponent<CinemachineFollow>();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        float originalZoom = (float)typeof(CameraTracker).GetField("_zoomScale", flags).GetValue(tracker);
        Quaternion rotation = camera.transform.rotation;
        Vector3 offset = follow.FollowOffset;
        float size = camera.Lens.OrthographicSize;
        try
        {
            for (int side = 0; side < 4; side++)
            {
                float currentZoom = (float)typeof(CameraTracker).GetField("_zoomScale", flags).GetValue(tracker);
                tracker.Zoom((side % 2 == 0 ? 0.4f : 3f) / currentZoom);
                Vector3 savedOffset = follow.FollowOffset;
                float savedSize = camera.Lens.OrthographicSize;
                int checkedFrames = 0;
                string error = null;
                var play = view.PlayAsync(new[] { 1, 2, 3, 4, 5, 6 });
                while (play.Status == UniTaskStatus.Pending)
                {
                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
                    if (!label.gameObject.activeSelf) continue;
                    Physics.SyncTransforms();
                    foreach (var contact in die.parent.GetComponentsInChildren<DiceRollContact>())
                    {
                        Bounds bounds = contact.GetComponent<Renderer>().bounds;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            var point = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                                (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                            Vector3 screen = Camera.main.WorldToViewportPoint(point);
                            if (screen.z <= 0f || screen.x < 0f || screen.x > 1f || screen.y < 0f || screen.y > 1f)
                                error = "A settled die was clipped by the camera.";
                        }
                        Vector3 direction = bounds.center - Camera.main.transform.position;
                        if (Physics.Raycast(Camera.main.transform.position, direction.normalized, out var hit, direction.magnitude) &&
                            hit.collider != contact.GetComponent<Collider>())
                            error = "Board geometry hid a settled die: " + hit.collider.name;
                    }
                    if (side == 0 && checkedFrames == 10)
                        ScreenCapture.CaptureScreenshot("Temp/dice-center-preview.png");
                    checkedFrames++;
                }
                await play;
                if (error != null || checkedFrames == 0) throw new Exception($"Side {side}: {error ?? "No result was displayed."}");
                if (Vector3.Distance(follow.FollowOffset, savedOffset) > 0.001f || Mathf.Abs(camera.Lens.OrthographicSize - savedSize) > 0.001f)
                    throw new Exception("The user's zoom was not restored.");
                tracker.Rotate(90f);
            }
            return "PASS: six dice visible from all four board sides, no viewport clipping or board occlusion; minimum/maximum manual zoom restored.";
        }
        finally
        {
            float currentZoom = (float)typeof(CameraTracker).GetField("_zoomScale", flags).GetValue(tracker);
            tracker.Zoom(originalZoom / currentZoom);
            camera.transform.rotation = rotation;
            follow.FollowOffset = offset;
            camera.Lens.OrthographicSize = size;
        }
    }
}
