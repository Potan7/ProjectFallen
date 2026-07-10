using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Runtime.Card;

namespace ProjectFallen.Editor.Card
{
    [CustomEditor(typeof(CardDataSheet))]
    public sealed class CardDataSheetEditor : UnityEditor.Editor
    {
        private SerializedProperty _cards;

        private void OnEnable()
        {
            _cards = serializedObject.FindProperty("cards");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawCards();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawCards()
        {
            EditorGUILayout.LabelField("Card Collection", EditorStyles.boldLabel);

            for (int i = 0; i < _cards.arraySize; i++)
            {
                SerializedProperty card = _cards.GetArrayElementAtIndex(i);
                DrawCard(card, i);
            }

            if (GUILayout.Button("Add Card"))
            {
                _cards.InsertArrayElementAtIndex(_cards.arraySize);
            }
        }

        private void DrawCard(SerializedProperty card, int index)
        {
            SerializedProperty cardId = card.FindPropertyRelative("cardId");
            SerializedProperty cardName = card.FindPropertyRelative("cardName");
            string label = string.IsNullOrWhiteSpace(cardName.stringValue)
                ? $"Card {index + 1}"
                : $"{cardName.stringValue} ({cardId.intValue})";

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            card.isExpanded = EditorGUILayout.Foldout(card.isExpanded, label, true);

            if (GUILayout.Button("Remove", GUILayout.Width(70f)))
            {
                _cards.DeleteArrayElementAtIndex(index);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.EndHorizontal();

            if (card.isExpanded)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(cardId);
                EditorGUILayout.PropertyField(cardName);
                EditorGUILayout.PropertyField(card.FindPropertyRelative("cardImage"));
                EditorGUILayout.PropertyField(card.FindPropertyRelative("cardDescription"));
                EditorGUILayout.PropertyField(card.FindPropertyRelative("cardType"));

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Use Rule", EditorStyles.boldLabel);
                DrawManagedReferenceList(card.FindPropertyRelative("useConditions"), typeof(CardCondition), "Conditions");
                DrawManagedReference(card.FindPropertyRelative("targetSelector"), typeof(CardTargetSelector), "Target Selector");
                DrawManagedReferenceList(card.FindPropertyRelative("useEffects"), typeof(CardEffect), "Effects");
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private static void DrawManagedReferenceList(SerializedProperty property, Type baseType, string label)
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                EditorGUILayout.BeginHorizontal();
                DrawManagedReference(element, baseType, $"{label} {i + 1}");

                if (GUILayout.Button("-", GUILayout.Width(24f)))
                {
                    property.DeleteArrayElementAtIndex(i);
                    EditorGUILayout.EndHorizontal();
                    return;
                }

                EditorGUILayout.EndHorizontal();
            }

            if (GUILayout.Button($"Add {label}"))
            {
                ShowTypeMenu(property, baseType, true);
            }
        }

        private static void DrawManagedReference(SerializedProperty property, Type baseType, string label)
        {
            Type currentType = property.managedReferenceValue?.GetType();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(EditorGUIUtility.labelWidth - 12f));

            if (GUILayout.Button(currentType?.Name ?? "Select Type", EditorStyles.popup))
            {
                ShowTypeMenu(property, baseType, false);
            }

            EditorGUILayout.EndHorizontal();

            if (currentType != null)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(property, GUIContent.none, true);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private static void ShowTypeMenu(SerializedProperty property, Type baseType, bool addToList)
        {
            string propertyPath = property.propertyPath;
            SerializedObject serializedObject = property.serializedObject;
            var menu = new GenericMenu();

            if (!addToList)
            {
                menu.AddItem(new GUIContent("None"), property.managedReferenceValue == null, () =>
                    SetManagedReference(serializedObject, propertyPath, null, false));
                menu.AddSeparator(string.Empty);
            }

            foreach (Type type in GetAssignableTypes(baseType))
            {
                Type capturedType = type;
                menu.AddItem(new GUIContent(capturedType.Name), false, () =>
                    SetManagedReference(serializedObject, propertyPath, capturedType, addToList));
            }

            menu.ShowAsContext();
        }

        private static IReadOnlyList<Type> GetAssignableTypes(Type baseType)
        {
            var types = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom(baseType))
            {
                if (!type.IsClass || type.IsAbstract || type.IsGenericType || !type.IsSerializable)
                    continue;

                if (type.GetConstructor(Type.EmptyTypes) == null)
                    continue;

                types.Add(type);
            }

            types.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
            return types;
        }

        private static void SetManagedReference(SerializedObject serializedObject, string propertyPath, Type type, bool addToList)
        {
            Undo.RecordObjects(serializedObject.targetObjects, "Change Card Rule Type");
            serializedObject.Update();

            SerializedProperty property = serializedObject.FindProperty(propertyPath);
            if (addToList)
            {
                property.InsertArrayElementAtIndex(property.arraySize);
                property = property.GetArrayElementAtIndex(property.arraySize - 1);
            }

            property.managedReferenceValue = type == null ? null : Activator.CreateInstance(type);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
