using System;
using System.Linq;
using Runtime.Game.Card;
using Runtime.Game.Card.Packs;
using Runtime.Game.UI.Common;
using Runtime.Game.UI.GamePlay;
using Runtime.Shared;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Unity CLI: command script run Tools/Tests/CardIllustrationSmoke.cs (Edit Mode, GameScene open).
public static class CardIllustrationSmoke
{
    private static void Capture(Camera camera, RenderTexture target, string name)
    {
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var capture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            capture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            capture.Apply();
            System.IO.Directory.CreateDirectory("Temp/CardIllustrations");
            System.IO.File.WriteAllBytes("Temp/CardIllustrations/" + name + ".png", capture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(capture);
        }
    }

    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Use Edit Mode.");
        AssetDatabase.Refresh();
        using var catalog = CardPackLoader.Load(CardPackLoader.DefaultFolders);
        var cards = catalog.Cards.Where(card => card.namespaceId.StartsWith("core:", StringComparison.Ordinal)).ToArray();
        if (cards.Length != 31 || cards.Any(card => card.cardImage == null))
            throw new Exception("A core card illustration is missing.");
        var originalDetail = UnityEngine.Object.FindFirstObjectByType<CardDetailView>(FindObjectsInactive.Include);
        if (originalDetail == null) throw new Exception("Open GameScene first.");
        var root = new GameObject("Card illustration check");
        var target = new RenderTexture(1680, 1200, 24);
        try
        {
            var cameraObject = new GameObject("Preview camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.position = new Vector3(0, 0, -10);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 300;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.065f, .08f, .11f);
            camera.cullingMask = 1 << 5;
            camera.targetTexture = target;
            var canvasObject = new GameObject("Preview canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.layer = 5;
            canvasObject.transform.SetParent(root.transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(840, 600);
            var prefab = AssetDatabase.LoadAssetAtPath<UICardView>("Assets/Prefabs/Card.prefab");
            var itemPrefab = AssetDatabase.LoadAssetAtPath<CardEncyclopediaItem>("Assets/Prefabs/UI/CardEncyclopediaItem.prefab");
            var view = UnityEngine.Object.Instantiate(prefab, canvas.transform);
            var encyclopedia = UnityEngine.Object.Instantiate(itemPrefab, canvas.transform);
            var viewData = new SerializedObject(view);
            var artwork = (Image)viewData.FindProperty("artworkImage").objectReferenceValue;
            var placeholder = (TMP_Text)viewData.FindProperty("artworkPlaceholder").objectReferenceValue;
            var encyclopediaData = new SerializedObject(encyclopedia);
            var encyclopediaArt = (Image)encyclopediaData.FindProperty("cardImage").objectReferenceValue;
            foreach (var card in cards)
            {
                view.Setup(new HandCard(1, card.namespaceId), card, null);
                if (!artwork.gameObject.activeSelf || artwork.sprite != card.cardImage || placeholder.gameObject.activeSelf)
                    throw new Exception("Card art binding failed: " + card.namespaceId);
                view.SetFaceDown(true);
                if (artwork.gameObject.activeSelf || placeholder.gameObject.activeSelf)
                    throw new Exception("Face-down card reveals art: " + card.namespaceId);
                view.Release();
                view.Setup(new HandCard(1, card.namespaceId), card, null);
                if (!artwork.gameObject.activeSelf) throw new Exception("Pooled art did not restore.");
                encyclopedia.Bind(card, null);
                if (!encyclopediaArt.enabled || encyclopediaArt.sprite != card.cardImage)
                    throw new Exception("Encyclopedia art binding failed.");
            }
            UnityEngine.Object.DestroyImmediate(view.gameObject);
            UnityEngine.Object.DestroyImmediate(encyclopedia.gameObject);
            string[] sampleIds = { "cancel_any_card", "kidnap", "popstar", "classic_trap", "great_depression", "lawless_zone", "big_red_button", "sick_potato" };
            for (int i = 0; i < sampleIds.Length; i++)
            {
                var card = cards.Single(value => value.namespaceId == "core:" + sampleIds[i]);
                var sample = UnityEngine.Object.Instantiate(prefab, canvas.transform);
                sample.Setup(new HandCard(i + 1, card.namespaceId), card, null);
                ((RectTransform)sample.transform).anchoredPosition = new Vector2(-315 + 210 * (i % 4), i < 4 ? 145 : -145);
            }
            Capture(camera, target, "cards-preview");

            foreach (var sample in canvas.GetComponentsInChildren<UICardView>()) sample.gameObject.SetActive(false);
            var detail = UnityEngine.Object.Instantiate(originalDetail, canvas.transform);
            detail.transform.localScale = Vector3.one;
            detail.transform.localRotation = Quaternion.identity;
            ((RectTransform)detail.transform).anchoredPosition3D = Vector3.zero;
            foreach (var child in detail.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 5;
            detail.SendMessage("Awake");
            camera.orthographicSize = 390;
            var detailData = new SerializedObject(detail);
            var enlarged = (UICardView)detailData.FindProperty("enlargedCard").objectReferenceValue;
            foreach (var card in cards)
            {
                detail.Show(card);
                var enlargedData = new SerializedObject(enlarged);
                var enlargedArt = (Image)enlargedData.FindProperty("artworkImage").objectReferenceValue;
                if (enlargedArt.sprite != card.cardImage || !enlargedArt.gameObject.activeSelf)
                    throw new Exception("Enlarged art binding failed.");
                detail.Hide(card);
            }
            detail.Show(cards.Single(card => card.namespaceId == "core:popstar"));
            Capture(camera, target, "detail-preview");
            return "PASS: 31 generated PNGs loaded through JSON; front/back, pooled reuse, encyclopedia and enlarged view verified. Temp/CardIllustrations/cards-preview.png; detail-preview.png";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
