using Runtime.Game.Card.Packs;
using UnityEditor;
using UnityEngine;

namespace ProjectFallen.Editor.Card.Import
{
    internal sealed class CardJsonImportWindow : EditorWindow
    {
        private Vector2 _scrollPosition;
        private string _reportText = "Validate JSON 또는 Import All을 실행하십시오.";

        [MenuItem("Tools/Project Fallen/Card Data/Importer")]
        private static void Open()
        {
            GetWindow<CardJsonImportWindow>("Card JSON Importer");
        }

        [MenuItem("Tools/Project Fallen/Card Data/Validate JSON")]
        private static void ValidateFromMenu()
        {
            ShowReport(CardJsonImporter.ValidateAll());
        }

        [MenuItem("Tools/Project Fallen/Card Data/Import All")]
        private static void ImportFromMenu()
        {
            ShowReport(CardJsonImporter.ImportAll());
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Card JSON (runtime source)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Source: {CardJsonImporter.SourceFolder}");
            EditorGUILayout.LabelField($"Additional packs: {CardPackLoader.AdditionalFolder}");
            EditorGUILayout.Space();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate JSON", GUILayout.Height(28f)))
                    _reportText = CardJsonImporter.ValidateAll().ToString();

                if (GUILayout.Button("Import All", GUILayout.Height(28f)))
                    _reportText = CardJsonImporter.ImportAll().ToString();
            }

            if (GUILayout.Button("Open Card JSON Folder"))
            {
                Object folder = AssetDatabase.LoadAssetAtPath<Object>(
                    CardJsonImporter.SourceFolder);
                Selection.activeObject = folder;
                EditorGUIUtility.PingObject(folder);
            }

            EditorGUILayout.Space();
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);
            EditorGUILayout.TextArea(_reportText, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static void ShowReport(CardJsonImportReport report)
        {
            CardJsonImportWindow window =
                GetWindow<CardJsonImportWindow>("Card JSON Importer");
            window._reportText = report.ToString();
            window.Repaint();

            if (report.Succeeded)
                Debug.Log(report);
            else
                Debug.LogError(report);
        }
    }
}
