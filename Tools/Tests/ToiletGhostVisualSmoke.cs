using System;
using System.Reflection;
using Runtime.Game.UI.GamePlay;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class ToiletGhostVisualSmoke
{
    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Use Edit Mode.");
        var original = UnityEngine.Object.FindFirstObjectByType<GameUIView>(FindObjectsInactive.Include);
        var originalData = new SerializedObject(original);
        var source = (GameObject)originalData.FindProperty("toiletGhostOverlay").objectReferenceValue;
        if (source.activeSelf) throw new Exception("Ghost should start hidden.");
        var root = new GameObject("Ghost visual check");
        var target = new RenderTexture(1920, 1080, 24);
        try
        {
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.layer = 5;
            canvasObject.transform.SetParent(root.transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)canvas.transform;
            canvasRect.sizeDelta = new Vector2(1920, 1080);
            var overlay = UnityEngine.Object.Instantiate(source, canvas.transform);
            var image = overlay.GetComponent<Image>();
            if (image.sprite == null || image.sprite.name != "toilet_ghost_jumpscare")
                throw new Exception("Generated sprite is not assigned.");
            var laterPopup = new GameObject("Later popup", typeof(RectTransform));
            laterPopup.transform.SetParent(canvas.transform, false);
            var host = root.AddComponent<GameUIView>();
            var data = new SerializedObject(host);
            data.FindProperty("toiletGhostOverlay").objectReferenceValue = overlay;
            var silentAudio = root.AddComponent<AudioSource>();
            silentAudio.mute = true;
            silentAudio.clip = ((AudioSource)originalData.FindProperty("toiletGhostAudio").objectReferenceValue).clip;
            data.FindProperty("toiletGhostAudio").objectReferenceValue = silentAudio;
            data.ApplyModifiedPropertiesWithoutUndo();
            bool hiddenCallback = false;
            host.ShowToiletGhost(() => hiddenCallback = true);
            host.CancelInvoke();
            if (!overlay.activeSelf || overlay.transform.GetSiblingIndex() != canvas.transform.childCount - 1)
                throw new Exception("Ghost did not appear above later popups.");
            foreach (float width in new[] { 1440f, 2560f, 1920f })
            {
                canvasRect.sizeDelta = new Vector2(width, 1080);
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
                Canvas.ForceUpdateCanvases();
                var size = image.rectTransform.rect.size;
                float aspect = (float)image.sprite.texture.width / image.sprite.texture.height;
                if (size.x < width - 1 || size.y < 1079 || Mathf.Abs(size.x / size.y - aspect) > .01f)
                    throw new Exception("Ghost does not cover the viewport without distortion.");
            }
            var cameraObject = new GameObject("Camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.position = new Vector3(0, 0, -10);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 540;
            camera.cullingMask = 1 << 5;
            camera.targetTexture = target;
            canvas.worldCamera = camera;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var capture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            capture.Apply();
            System.IO.Directory.CreateDirectory("Tools/Art/Previews");
            System.IO.File.WriteAllBytes("Tools/Art/Previews/toilet-ghost-jumpscare.png", capture.EncodeToPNG());
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(capture);
            typeof(GameUIView).GetMethod("HideToiletGhost", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(host, null);
            if (overlay.activeSelf || !hiddenCallback) throw new Exception("Ghost did not hide and restore its input callback.");
            return "PASS: sprite binding, initially hidden, display order, 4:3 / 16:9 / ultrawide coverage, hide callback. Tools/Art/Previews/toilet-ghost-jumpscare.png";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
