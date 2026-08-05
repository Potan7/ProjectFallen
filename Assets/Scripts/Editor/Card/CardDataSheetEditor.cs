using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Runtime.Game.Card;

namespace ProjectFallen.Editor.Card
{
    [CustomEditor(typeof(CardDataSheet))]
    public sealed class CardDataSheetEditor : UnityEditor.Editor
    {
        private SerializedProperty _dataPackName;
        private SerializedProperty _dataPackVersion;
        private SerializedProperty _cards;

        private void OnEnable()
        {
            _dataPackName = serializedObject.FindProperty("dataPackName");
            _dataPackVersion = serializedObject.FindProperty("dataPackVersion");
            _cards = serializedObject.FindProperty("cards");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.PropertyField(_dataPackName);
            EditorGUILayout.PropertyField(_dataPackVersion);
            EditorGUILayout.Space();
            DrawCards();

            if (serializedObject.ApplyModifiedProperties())
            {
                CardDataSheetIdValidator.Invalidate();
                Repaint();
            }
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
            SerializedProperty namespaceId =
                card.FindPropertyRelative("namespaceId");
            SerializedProperty cardName = card.FindPropertyRelative("cardName");
            string label = string.IsNullOrWhiteSpace(cardName.stringValue)
                ? $"Card {index + 1}"
                : $"{cardName.stringValue} ({namespaceId.stringValue})";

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
                EditorGUILayout.PropertyField(namespaceId);
                DrawCardIdConflicts(index, namespaceId.stringValue);
                EditorGUILayout.PropertyField(card.FindPropertyRelative("category"));
                EditorGUILayout.PropertyField(cardName);
                EditorGUILayout.PropertyField(card.FindPropertyRelative("cardImage"));
                EditorGUILayout.PropertyField(card.FindPropertyRelative("cardDescription"));
                EditorGUILayout.PropertyField(card.FindPropertyRelative("cardType"));

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Use Rule", EditorStyles.boldLabel);
                DrawManagedReferenceList(card.FindPropertyRelative("useConditions"), typeof(CardCondition), "Conditions");
                DrawManagedReference(card.FindPropertyRelative("targetSelector"), typeof(CardTargetSelector), "Target Selector");
                DrawManagedReferenceList(card.FindPropertyRelative("useEffects"), typeof(CardEffect), "Effects");

                if ((CardType)card.FindPropertyRelative("cardType").enumValueIndex == CardType.Counter)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Response Rule", EditorStyles.boldLabel);
                    EditorGUILayout.PropertyField(
                        card.FindPropertyRelative("responseTarget"));
                    DrawManagedReferenceList(
                        card.FindPropertyRelative("responseConditions"),
                        typeof(CardResponseCondition),
                        "Response Conditions");
                    DrawManagedReferenceList(
                        card.FindPropertyRelative("responseEffects"),
                        typeof(CardResponseEffect),
                        "Response Effects");
                }

                if ((CardType)card.FindPropertyRelative("cardType").enumValueIndex == CardType.Trap)
                {
                    DrawTrapRule(card.FindPropertyRelative("trapDefinition"));
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawCardIdConflicts(int cardIndex, string namespaceId)
        {
            var currentSheet = (CardDataSheet)target;
            IReadOnlyList<CardDataSheetIdValidator.CardLocation> conflicts =
                CardDataSheetIdValidator.GetConflicts(
                    currentSheet,
                    cardIndex,
                    namespaceId);

            if (conflicts.Count == 0)
                return;

            for (int i = 0; i < conflicts.Count; i++)
            {
                CardDataSheetIdValidator.CardLocation conflict = conflicts[i];
                string cardName = string.IsNullOrWhiteSpace(conflict.CardName)
                    ? "(Unnamed Card)"
                    : conflict.CardName;

                EditorGUILayout.HelpBox(
                    $"Namespace ID {namespaceId} conflicts with:\n" +
                    $"{conflict.AssetPath}\n" +
                    $"{cardName} [index {conflict.CardIndex}]",
                    MessageType.Error);

                if (GUILayout.Button($"Select {conflict.Sheet.name}"))
                {
                    Selection.activeObject = conflict.Sheet;
                    EditorGUIUtility.PingObject(conflict.Sheet);
                }
            }
        }

        private static void DrawTrapRule(SerializedProperty trapDefinition)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Trap Rule", EditorStyles.boldLabel);

            DrawManagedReference(
                trapDefinition.FindPropertyRelative("binding"),
                typeof(TrapBindingDefinition),
                "Binding");
            DrawManagedReference(
                trapDefinition.FindPropertyRelative("triggerCondition"),
                typeof(TrapTriggerCondition),
                "Trigger Condition");
            DrawManagedReferenceList(
                trapDefinition.FindPropertyRelative("activationEffects"),
                typeof(CardEffect),
                "Activation Effects");

            EditorGUILayout.PropertyField(trapDefinition.FindPropertyRelative("consumePolicy"));
            EditorGUILayout.PropertyField(trapDefinition.FindPropertyRelative("activationCount"));
            EditorGUILayout.PropertyField(trapDefinition.FindPropertyRelative("priority"));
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
