using System;
using Runtime.Game.UI.Common;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Unity CLI: command script run Tools/SetupCardPlaceholders.cs (Edit Mode).
public static class SetupCardPlaceholders
{
    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Exit Play Mode first.");
        AssetDatabase.Refresh();
        string[] categories = { "Normal", "Trap", "Counter", "Wild" };
        var fronts = new Sprite[4];
        var backs = new Sprite[4];
        for (int i = 0; i < categories.Length; i++)
        {
            foreach (string side in new[] { "Front", "Back" })
            {
                string path = "Assets/Art/Cards/Placeholders/" + categories[i] + side + ".png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                (side == "Front" ? fronts : backs)[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
        }

        Action<UICardView> configure = view =>
        {
            var data = new SerializedObject(view);
            for (int i = 0; i < 4; i++)
            {
                foreach (string field in new[] { "categoryFronts", "categoryBacks" })
                {
                    var array = data.FindProperty(field);
                    array.arraySize = 4;
                    array.GetArrayElementAtIndex(i).objectReferenceValue = field == "categoryFronts" ? fronts[i] : backs[i];
                }
            }
            var title = (TextMeshProUGUI)data.FindProperty("cardName").objectReferenceValue;
            var description = (TextMeshProUGUI)data.FindProperty("cardDescription").objectReferenceValue;
            var background = (Image)data.FindProperty("cardImage").objectReferenceValue;
            background.sprite = fronts[0];
            background.type = Image.Type.Simple;
            background.color = Color.white;

            // 비율 기반 배치로 손패와 확대 카드에 같은 틀을 사용합니다.
            Action<RectTransform, Vector2, Vector2> fit = (rect, min, max) =>
            {
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            };
            fit(title.rectTransform, new Vector2(.065f, .84f), new Vector2(.935f, .97f));
            fit(description.rectTransform, new Vector2(.075f, .075f), new Vector2(.925f, .368f));
            foreach (var text in new[] { title, description })
            {
                text.color = new Color(.095f, .135f, .18f);
                text.enableAutoSizing = true;
                text.fontSizeMin = 9;
                text.fontSizeMax = text == title ? 18 : 13;
                text.alignment = TextAlignmentOptions.Center;
                text.raycastTarget = false;
            }
            title.text = "카드 이름";
            description.text = "카드 효과 설명";
            var art = view.transform.Find("Artwork");
            if (art == null)
            {
                var obj = new GameObject("Artwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                art = obj.transform;
                art.SetParent(view.transform, false);
            }
            fit((RectTransform)art, new Vector2(.06f, .4f), new Vector2(.94f, .754f));
            art.gameObject.layer = view.gameObject.layer;
            var image = art.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            art.gameObject.SetActive(false);
            data.FindProperty("artworkImage").objectReferenceValue = image;

            var placeholder = view.transform.Find("ArtworkPlaceholder");
            if (placeholder == null)
            {
                var obj = new GameObject("ArtworkPlaceholder", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                placeholder = obj.transform;
                placeholder.SetParent(view.transform, false);
            }
            fit((RectTransform)placeholder, new Vector2(.09f, .415f), new Vector2(.91f, .745f));
            placeholder.gameObject.layer = view.gameObject.layer;
            var label = placeholder.GetComponent<TextMeshProUGUI>();
            label.font = title.font;
            label.fontSharedMaterial = title.fontSharedMaterial;
            label.color = new Color(.85f, .88f, .9f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 18;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = "카드 이름\n<size=60%>임시 이미지</size>";
            placeholder.gameObject.SetActive(true);
            data.FindProperty("artworkPlaceholder").objectReferenceValue = label;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
        };

        string prefabPath = "Assets/Prefabs/Card.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            configure(prefab.GetComponent<UICardView>());
            PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }

        string scenePath = "Assets/Scenes/GameScene.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("GameScene has unsaved changes; save it before setup.");
        foreach (var root in scene.GetRootGameObjects())
            foreach (var view in root.GetComponentsInChildren<UICardView>(true)) configure(view);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
        AssetDatabase.SaveAssets();
        return "Applied 4 front/back pairs, text placeholders, and existing GameScene card views.";
    }
}
