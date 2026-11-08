using System;
using Runtime.Game.UI.GamePlay;
using Runtime.Game.UI.Player;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class SetupMainCardHoverProfiles
{
    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Run in Edit Mode.");
        const string path = "Assets/Scenes/GameScene.unity";
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            GameUIView ui = null;
            PlayerProfileContainerView profiles = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<GameUIView>(true) is GameUIView found) ui = found;
                if (root.GetComponentInChildren<PlayerProfileContainerView>(true) is PlayerProfileContainerView container) profiles = container;
            }
            if (ui == null || profiles == null) throw new Exception("Game UI or profiles are missing.");
            var log = ui.GameLogWindow;
            var serializedLog = new SerializedObject(log);
            var row = serializedLog.FindProperty("hoverParticipants").objectReferenceValue as RectTransform;
            if (row == null)
            {
                row = CreateRect("HoverParticipants", log.transform, new Vector2(0f, 12f), new Vector2(160f, 52f));
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 0f);
                var background = row.gameObject.AddComponent<Image>();
                background.color = new Color(0.035f, 0.055f, 0.09f, 0.96f);
                background.raycastTarget = false;
                var caster = CreateRect("Caster", row, new Vector2(-48f, 0f), new Vector2(38f, 38f)).gameObject.AddComponent<Image>();
                var target = CreateRect("Target", row, new Vector2(48f, 0f), new Vector2(38f, 38f)).gameObject.AddComponent<Image>();
                caster.preserveAspect = target.preserveAspect = true;
                caster.raycastTarget = target.raycastTarget = false;
                var arrow = CreateRect("Arrow", row, Vector2.zero, new Vector2(36f, 40f)).gameObject.AddComponent<TextMeshProUGUI>();
                var sourceText = serializedLog.FindProperty("logText").objectReferenceValue as TextMeshProUGUI;
                arrow.font = sourceText.font;
                arrow.text = "→";
                arrow.fontSize = 27f;
                arrow.alignment = TextAlignmentOptions.Center;
                arrow.color = new Color(1f, 0.84f, 0.43f);
                arrow.raycastTarget = false;
                serializedLog.FindProperty("hoverParticipants").objectReferenceValue = row;
                serializedLog.FindProperty("hoverCasterImage").objectReferenceValue = caster;
                serializedLog.FindProperty("hoverTargetImage").objectReferenceValue = target;
                serializedLog.ApplyModifiedPropertiesWithoutUndo();
            }
            serializedLog.FindProperty("hoverTargetArrow").objectReferenceValue = row.Find("Arrow").gameObject;
            serializedLog.ApplyModifiedPropertiesWithoutUndo();
            row.gameObject.SetActive(false);
            var serializedUI = new SerializedObject(ui);
            serializedUI.FindProperty("playerProfiles").objectReferenceValue = profiles;
            serializedUI.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "Configured caster → target portrait strip above main-log hover cards.";
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
