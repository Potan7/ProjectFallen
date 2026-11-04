using System;
using Runtime.Game.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SetupDetachedDiceTray
{
    public static string Run()
    {
        if (Application.isPlaying) throw new Exception("Exit Play Mode first.");
        var view = UnityEngine.Object.FindFirstObjectByType<DicePresentationView>(FindObjectsInactive.Include);
        if (view == null || view.gameObject.scene.isDirty) throw new Exception("Open and save GameScene first.");
        var settings = new SerializedObject(view);
        var tray = (Transform)settings.FindProperty("detachedRollSurface").objectReferenceValue;
        if (tray == null)
        {
            tray = new GameObject("DetachedDiceTray").transform;
            tray.SetParent(view.transform, false);
            var board = (Runtime.Game.Board.BoardGeneratorView)settings.FindProperty("boardGenerator").objectReferenceValue;
            var boardSettings = new SerializedObject(board);
            var block = (MeshRenderer)boardSettings.FindProperty("fieldBasePrefab").objectReferenceValue;
            Material material = block.sharedMaterial;
            AddBlock("TraySurface", tray, new Vector3(0, -.12f, 0), new Vector3(1, .24f, 1), material, new Color(.055f, .11f, .16f));
            AddBlock("FrontTrim", tray, new Vector3(0, -.025f, -.5f), new Vector3(1.02f, .05f, .018f), material, new Color(.82f, .64f, .3f));
            AddBlock("BackTrim", tray, new Vector3(0, -.025f, .5f), new Vector3(1.02f, .05f, .018f), material, new Color(.82f, .64f, .3f));
            AddBlock("LeftTrim", tray, new Vector3(-.5f, -.025f, 0), new Vector3(.018f, .05f, 1), material, new Color(.82f, .64f, .3f));
            AddBlock("RightTrim", tray, new Vector3(.5f, -.025f, 0), new Vector3(.018f, .05f, 1), material, new Color(.82f, .64f, .3f));
        }
        foreach (Transform child in tray)
            if (child.name != "TraySurface")
            {
                Vector3 position = child.localPosition;
                position.y = .005f; // 바닥과 테두리의 윗면이 겹쳐 깜빡이지 않게 띄웁니다.
                child.localPosition = position;
            }
        tray.gameObject.SetActive(false);
        settings.FindProperty("detachedRollSurface").objectReferenceValue = tray;
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveScene(view.gameObject.scene);
        return "Detached dice tray authored and assigned in GameScene.";
    }
    private static void AddBlock(string name, Transform parent, Vector3 position, Vector3 scale, Material material, Color color)
    {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name; block.transform.SetParent(parent, false);
        block.transform.localPosition = position; block.transform.localScale = scale;
        UnityEngine.Object.DestroyImmediate(block.GetComponent<Collider>());
        var renderer = block.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        // 씬을 다시 열어도 트레이 색상이 유지되도록 머티리얼 에셋으로 저장합니다.
        string path = "Assets/Art/Effects/" + (name == "TraySurface" ? "DiceTraySurface" : "DiceTrayTrim") + ".mat";
        var colored = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (colored == null)
        {
            colored = new Material(material) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            colored.SetColor("_BaseColor", color); colored.SetColor("_Color", color);
            AssetDatabase.CreateAsset(colored, path);
        }
        renderer.sharedMaterial = colored;
    }
}
