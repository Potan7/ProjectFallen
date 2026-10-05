using Runtime.Game.Board;
using UnityEditor;
using UnityEngine;

namespace ProjectFallen.EditorTools
{
    [CustomEditor(typeof(BoardMapSettings))]
    public sealed class BoardMapSettingsEditor : UnityEditor.Editor
    {
        private SerializedProperty _trackLength;
        private SerializedProperty _wildTileCount;
        private SerializedProperty _slots;

        private void OnEnable()
        {
            _trackLength = serializedObject.FindProperty("trackLength");
            _wildTileCount = serializedObject.FindProperty("wildTileCount");
            _slots = serializedObject.FindProperty("slots");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(_trackLength);
            EditorGUILayout.PropertyField(_wildTileCount);
            EditorGUILayout.Space();
            DrawWeightSummary();
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Slots", EditorStyles.boldLabel);
            for (int i = 0; i < _slots.arraySize; i++)
                DrawSlot(i);

            if (GUILayout.Button("Add Slot"))
                ShowAddMenu();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawWeightSummary()
        {
            int totalWeight = 0;
            for (int i = 0; i < _slots.arraySize; i++)
            {
                if (_slots.GetArrayElementAtIndex(i).managedReferenceValue is DrawBoardSlotDefinition draw && draw.IsWildDraw)
                    continue;
                SerializedProperty weight =
                    _slots.GetArrayElementAtIndex(i).FindPropertyRelative("weight");
                if (weight != null)
                    totalWeight += Mathf.Max(0, weight.intValue);
            }

            EditorGUILayout.LabelField("Weight Summary", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Total", totalWeight.ToString());

            if (totalWeight == 0)
            {
                EditorGUILayout.HelpBox(
                    "At least one slot needs a weight greater than zero.",
                    MessageType.Warning);
                return;
            }

            for (int i = 0; i < _slots.arraySize; i++)
            {
                SerializedProperty slot = _slots.GetArrayElementAtIndex(i);
                if (slot.managedReferenceValue is DrawBoardSlotDefinition draw && draw.IsWildDraw)
                {
                    EditorGUILayout.LabelField("Wild Draw", $"{((BoardMapSettings)target).WildTileCount} fixed tiles (even spacing)");
                    continue;
                }
                SerializedProperty weight = slot.FindPropertyRelative("weight");
                int value = weight != null ? Mathf.Max(0, weight.intValue) : 0;
                float probability = value * 100f / totalWeight;
                EditorGUILayout.LabelField(
                    GetSlotName(slot),
                    $"{value}  ({probability:0.##}%)");
            }
        }

        private void DrawSlot(int index)
        {
            SerializedProperty slot = _slots.GetArrayElementAtIndex(index);
            SerializedProperty color = slot.FindPropertyRelative("displayColor");

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    Rect swatch = GUILayoutUtility.GetRect(14f, 14f, GUILayout.Width(14f));
                    EditorGUI.DrawRect(
                        swatch,
                        color != null ? color.colorValue : Color.clear);
                    EditorGUILayout.LabelField(
                        $"{index + 1}. {GetSlotName(slot)}",
                        EditorStyles.boldLabel);

                    if (GUILayout.Button("Remove", GUILayout.Width(64f)))
                    {
                        RemoveSlot(index);
                        GUIUtility.ExitGUI();
                    }
                }

                EditorGUILayout.PropertyField(slot, GUIContent.none, true);
                if (slot.managedReferenceValue is DrawBoardSlotDefinition draw && draw.IsWildDraw)
                    EditorGUILayout.HelpBox("Wild Draw uses Wild Tile Count and even spacing; its Weight is ignored.", MessageType.Info);
            }
        }

        private void ShowAddMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(
                new GUIContent("Normal"),
                false,
                () => AddSlot(new NormalBoardSlotDefinition(1)));
            menu.AddItem(
                new GUIContent("Draw"),
                false,
                () => AddSlot(new DrawBoardSlotDefinition(1)));
            menu.AddItem(
                new GUIContent("Wild Draw"),
                false,
                () => AddSlot(new DrawBoardSlotDefinition(1, Runtime.Game.Card.CardPoolIds.WildOnly)));
            menu.AddItem(
                new GUIContent("Move/Backward"),
                false,
                () => AddSlot(new MoveBoardSlotDefinition(-1, 1)));
            menu.AddItem(
                new GUIContent("Move/Forward"),
                false,
                () => AddSlot(new MoveBoardSlotDefinition(1, 1)));
            menu.ShowAsContext();
        }

        private void AddSlot(BoardSlotDefinition slot)
        {
            serializedObject.Update();
            int index = _slots.arraySize;
            _slots.InsertArrayElementAtIndex(index);
            _slots.GetArrayElementAtIndex(index).managedReferenceValue = slot;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private void RemoveSlot(int index)
        {
            serializedObject.Update();
            int previousCount = _slots.arraySize;
            _slots.DeleteArrayElementAtIndex(index);
            if (_slots.arraySize == previousCount)
                _slots.DeleteArrayElementAtIndex(index);
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private static string GetSlotName(SerializedProperty slot)
        {
            object value = slot.managedReferenceValue;
            if (value is NormalBoardSlotDefinition)
                return "Normal";
            if (value is DrawBoardSlotDefinition)
                return slot.FindPropertyRelative("drawPoolId").stringValue == Runtime.Game.Card.CardPoolIds.WildOnly
                    ? "Wild Draw"
                    : "Draw";
            if (value is MoveBoardSlotDefinition)
            {
                SerializedProperty amount = slot.FindPropertyRelative("moveAmount");
                return amount != null ? $"Move ({amount.intValue:+#;-#;0})" : "Move";
            }

            return value?.GetType().Name ?? "Missing Slot";
        }
    }
}
