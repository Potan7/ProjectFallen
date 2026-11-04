using System;
using System.Linq;
using Runtime.Lobby.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class SetupLobbyBots
{
    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Exit Play Mode first.");
        const string path = "Assets/Scenes/LobbyScene.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("Save LobbyScene before setup.");
        var manager = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LobbyUIManager>(true)).Single();
        var data = new SerializedObject(manager);
        var reference = (Button)data.FindProperty("roomSettingsButton").objectReferenceValue;
        var button = (Button)data.FindProperty("addBotButton").objectReferenceValue;
        if (button == null) button = UnityEngine.Object.Instantiate(reference, reference.transform.parent);
        button.name = "AddBotButton";
        button.transform.SetSiblingIndex(reference.transform.GetSiblingIndex() + 1);
        button.onClick = new Button.ButtonClickedEvent();
        ((RectTransform)button.transform).anchoredPosition = new Vector2(-440, -40);
        button.GetComponentInChildren<TMP_Text>(true).text = "봇 추가";
        data.FindProperty("addBotButton").objectReferenceValue = button;
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "Lobby bot button assigned. Host adds up to three bots; kick removes bots.";
    }
}
