using System;
using Runtime.Game.UI.Common;
using Runtime.Game.UI.GamePlay;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Unity CLI: command script run Tools/SetupCardDetailView.cs (Edit Mode).
public static class SetupCardDetailView
{
    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Exit Play Mode first.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/GameScene.unity");
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("Save GameScene before setup.");
        CardDetailView detail = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            detail = root.GetComponentInChildren<CardDetailView>(true);
            if (detail != null) break;
        }
        if (detail == null) throw new Exception("CardDetailView is missing.");
        var data = new SerializedObject(detail);
        var group = (CanvasGroup)data.FindProperty("panel").objectReferenceValue;
        group.alpha = 0;
        group.interactable = group.blocksRaycasts = false;
        var panel = (RectTransform)detail.transform.Find("Panel");
        panel.sizeDelta = new Vector2(900, 660);
        var info = (RectTransform)panel.Find("Image");
        info.GetComponent<VerticalLayoutGroup>().enabled = false;
        info.sizeDelta = new Vector2(380, 600);
        info.anchoredPosition = new Vector2(230, 0);
        var background = info.GetComponent<Image>();
        background.sprite = null;
        background.color = new Color(.055f, .075f, .12f, .98f);
        background.raycastTarget = false;
        string[] fields = { "cardNameText", "cardMetadataText", "cardDescriptionText" };
        for (int i = 0; i < fields.Length; i++)
        {
            var text = (TextMeshProUGUI)data.FindProperty(fields[i]).objectReferenceValue;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
            rect.pivot = new Vector2(.5f, 1);
            rect.anchoredPosition = new Vector2(0, i == 0 ? -24 : i == 1 ? -104 : -160);
            rect.sizeDelta = new Vector2(332, i == 0 ? 70 : i == 1 ? 36 : 400);
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = i == 0 ? 30 : i == 1 ? 20 : 23;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = i == 1 ? new Color(.5f, .75f, .95f) : new Color(.94f, .96f, 1);
            text.raycastTarget = false;
        }
        var enlarged = panel.Find("EnlargedCard");
        if (enlarged == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Card.prefab");
            enlarged = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, panel)).transform;
            enlarged.name = "EnlargedCard";
        }
        var cardRect = (RectTransform)enlarged;
        cardRect.anchorMin = cardRect.anchorMax = Vector2.one * .5f;
        cardRect.anchoredPosition = new Vector2(-210, 0);
        cardRect.localScale = Vector3.one * 2.4f;
        enlarged.gameObject.SetActive(false);
        data.FindProperty("enlargedCard").objectReferenceValue = enlarged.GetComponent<UICardView>();
        data.FindProperty("cardScale").floatValue = 2.4f;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (opened) EditorSceneManager.CloseScene(scene, true);
        return "Configured enlarged card and readable detail panel in GameScene.";
    }
}
