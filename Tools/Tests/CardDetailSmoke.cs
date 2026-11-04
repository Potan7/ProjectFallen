using System;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using Runtime.Game.UI.GamePlay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Unity CLI: command script run Tools/Tests/CardDetailSmoke.cs (Edit Mode).
public static class CardDetailSmoke
{
    public static string Run()
    {
        var original = UnityEngine.Object.FindFirstObjectByType<CardDetailView>(FindObjectsInactive.Include);
        if (original == null) throw new Exception("Open GameScene first.");
        var root = new GameObject("Card detail check");
        var target = new RenderTexture(1920, 1080, 24);
        try
        {
            var canvasObject = new GameObject("Preview canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.layer = 5;
            canvasObject.transform.SetParent(root.transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920, 1080);
            var cameraObject = new GameObject("Preview camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
            cameraObject.transform.position = new Vector3(0, 0, -10);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 540;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.08f, .1f, .14f);
            camera.cullingMask = 1 << 5;
            camera.targetTexture = target;
            canvas.worldCamera = camera;
            var detail = UnityEngine.Object.Instantiate(original, canvas.transform);
            detail.transform.localScale = Vector3.one;
            detail.transform.localRotation = Quaternion.identity;
            ((RectTransform)detail.transform).anchoredPosition3D = Vector3.zero;
            foreach (var child in detail.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 5;
            detail.SendMessage("Awake");
            var data = new SerializedObject(detail);
            var panel = (CanvasGroup)data.FindProperty("panel").objectReferenceValue;
            var enlarged = (UICardView)data.FindProperty("enlargedCard").objectReferenceValue;
            var description = (TextMeshProUGUI)data.FindProperty("cardDescriptionText").objectReferenceValue;
            var prefab = AssetDatabase.LoadAssetAtPath<UICardView>("Assets/Prefabs/Card.prefab");
            var source = UnityEngine.Object.Instantiate(prefab, canvas.transform);
            source.SetDetailCallbacks(detail.Show, detail.Hide);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right };
            for (int i = 0; i < 4; i++)
            {
                var card = new CardData { namespaceId = "detail:" + i, cardType = (CardType)i, cardName = "확대 카드 확인", cardDescription = "카드의 기본 효과입니다.", cardDetailedDescription = "추가 규칙과 주의사항도 함께 표시합니다." };
                source.Setup(new HandCard(i + 1, card.namespaceId), card, null);
                source.OnPointerClick(pointer);
                if (panel.alpha != 1 || enlarged.cardData != card || enlarged.transform.localScale.x != 2.4f)
                    throw new Exception("Right-click did not open enlarged card.");
                if (!description.text.Contains(card.cardDetailedDescription) || panel.blocksRaycasts)
                    throw new Exception("Description or input pass-through is incorrect.");
                detail.Hide(new CardData());
                if (panel.alpha != 1) throw new Exception("Stale exit closed the new card.");
                source.SetFaceDown(true);
                if (panel.alpha != 0) throw new Exception("Hidden card left detail visible.");
                source.OnPointerClick(pointer);
                if (panel.alpha != 0) throw new Exception("Hidden card opened detail.");
                source.SetFaceDown(false);
                source.OnPointerClick(pointer);
                source.OnPointerExit(pointer);
                if (panel.alpha != 0) throw new Exception("Pointer exit did not close detail.");
            }
            var preview = new CardData { namespaceId = "preview:trap", cardType = CardType.Trap, cardName = "클래식 함정", cardDescription = "상대가 도착하면 함정이 발동합니다.", cardDetailedDescription = "선택한 발판에 함정을 설치합니다.\n\n함정이 발동하면 대상 플레이어에게 카드 효과를 적용합니다. 비공개 함정 정보는 소유자에게만 표시됩니다." };
            source.gameObject.SetActive(false);
            detail.Show(preview);
            if (panel.alpha != 1 || !enlarged.gameObject.activeInHierarchy) throw new Exception("Preview is hidden.");
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var capture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            capture.Apply();
            System.IO.Directory.CreateDirectory("Temp/CardPlaceholders");
            System.IO.File.WriteAllBytes("Temp/CardPlaceholders/detail-preview.png", capture.EncodeToPNG());
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(capture);
            return "PASS: right click, 4 categories, enlarged scale, detailed text, stale exit, hidden-card guard, pointer exit. Temp/CardPlaceholders/detail-preview.png";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
