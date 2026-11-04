using System;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class CardPlaceholderSmoke
{
    public static string Run()
    {
        var root = new GameObject("Card placeholder check");
        var target = new RenderTexture(1680, 1200, 24);
        try
        {
            var cameraObject = new GameObject("Preview camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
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
            canvasObject.transform.SetParent(root.transform);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(840, 600);
            var prefab = AssetDatabase.LoadAssetAtPath<UICardView>("Assets/Prefabs/Card.prefab");
            string[] names = { "전진", "클래식 함정", "카드 무효화", "대공황" };
            string[] descriptions = { "앞으로 3칸 이동합니다.", "상대가 도착하면 함정이 발동합니다.", "사용 중인 카드의 효과를 취소합니다.", "모든 플레이어에게 효과를 적용합니다." };
            for (int i = 0; i < 4; i++)
            {
                for (int row = 0; row < 2; row++)
                {
                    var view = UnityEngine.Object.Instantiate(prefab, canvas.transform);
                    view.SendMessage("Awake");
                    var card = new CardData { namespaceId = "preview:" + i, cardType = (CardType)i, cardName = names[i], cardDescription = descriptions[i] };
                    view.Setup(new HandCard(i + 1, card.namespaceId), card, null);
                    view.SetFaceDown(true);
                    view.Release();
                    view.Setup(new HandCard(i + 1, card.namespaceId), card, null);
                    if (view.GetComponent<Image>().sprite.name != ((CardType)i) + "Front")
                        throw new Exception("Pooled card did not restore its front.");
                    view.SetFaceDown(row == 1);
                    var rect = (RectTransform)view.transform;
                    rect.anchoredPosition = new Vector2(-315 + 210 * i, row == 0 ? 145 : -145);
                    var serialized = new SerializedObject(view);
                    var placeholder = (TMPro.TextMeshProUGUI)serialized.FindProperty("artworkPlaceholder").objectReferenceValue;
                    var title = (TMPro.TextMeshProUGUI)serialized.FindProperty("cardName").objectReferenceValue;
                    var image = (Image)serialized.FindProperty("cardImage").objectReferenceValue;
                    if (placeholder.gameObject.activeSelf != (row == 0) || title.gameObject.activeSelf != (row == 0))
                        throw new Exception("Face-down card exposes front text.");
                    if (image.sprite == null || image.sprite.name != ((CardType)i) + (row == 0 ? "Front" : "Back"))
                        throw new Exception("Incorrect category sprite.");
                }
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var capture = new Texture2D(1680, 1200, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, 1680, 1200), 0, 0);
            capture.Apply();
            System.IO.Directory.CreateDirectory("Temp/CardPlaceholders");
            System.IO.File.WriteAllBytes("Temp/CardPlaceholders/preview.png", capture.EncodeToPNG());
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(capture);
            return "PASS: 4 categories x front/back; hidden text and assigned sprites. Preview: Temp/CardPlaceholders/preview.png";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
