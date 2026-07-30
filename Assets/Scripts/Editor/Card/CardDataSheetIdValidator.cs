using System;
using System.Collections.Generic;
using Runtime.Game.Card;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;

namespace ProjectFallen.Editor.Card
{
    [InitializeOnLoad]
    internal static class CardDataSheetIdValidator
    {
        internal readonly struct CardLocation
        {
            public CardDataSheet Sheet { get; }
            public string AssetPath { get; }
            public int CardIndex { get; }
            public string CardName { get; }

            public CardLocation(
                CardDataSheet sheet,
                string assetPath,
                int cardIndex,
                string cardName)
            {
                Sheet = sheet;
                AssetPath = assetPath;
                CardIndex = cardIndex;
                CardName = cardName;
            }
        }

        private static readonly Dictionary<string, List<CardLocation>> LocationsById =
            new(StringComparer.Ordinal);
        private static bool _isDirty = true;

        static CardDataSheetIdValidator()
        {
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
        }

        public static void Invalidate()
        {
            _isDirty = true;
        }

        public static IReadOnlyList<CardLocation> GetConflicts(
            CardDataSheet currentSheet,
            int cardIndex,
            string namespaceId)
        {
            RebuildIfNeeded();

            if (string.IsNullOrWhiteSpace(namespaceId) ||
                !LocationsById.TryGetValue(
                    namespaceId,
                    out List<CardLocation> locations) ||
                locations.Count <= 1)
            {
                return Array.Empty<CardLocation>();
            }

            var conflicts = new List<CardLocation>(locations.Count - 1);
            for (int i = 0; i < locations.Count; i++)
            {
                CardLocation location = locations[i];
                if (location.Sheet == currentSheet && location.CardIndex == cardIndex)
                    continue;

                conflicts.Add(location);
            }

            return conflicts;
        }

        private static void RebuildIfNeeded()
        {
            if (!_isDirty)
                return;

            _isDirty = false;
            LocationsById.Clear();

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
                return;

            string[] guids = AssetDatabase.FindAssets("t:CardDataSheet");
            for (int guidIndex = 0; guidIndex < guids.Length; guidIndex++)
            {
                string guid = guids[guidIndex];
                AddressableAssetEntry entry = settings.FindAssetEntry(guid, true);
                if (entry == null ||
                    !entry.labels.Contains(CardDataSheet.AddressableLabel))
                {
                    continue;
                }

                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                CardDataSheet sheet =
                    AssetDatabase.LoadAssetAtPath<CardDataSheet>(assetPath);
                if (sheet == null || sheet.cards == null)
                    continue;

                for (int cardIndex = 0; cardIndex < sheet.cards.Count; cardIndex++)
                {
                    CardData card = sheet.cards[cardIndex];
                    if (card == null ||
                        string.IsNullOrWhiteSpace(card.namespaceId))
                        continue;

                    if (!LocationsById.TryGetValue(
                            card.namespaceId,
                            out List<CardLocation> locations))
                    {
                        locations = new List<CardLocation>();
                        LocationsById.Add(card.namespaceId, locations);
                    }

                    locations.Add(new CardLocation(
                        sheet,
                        assetPath,
                        cardIndex,
                        card.cardName));
                }
            }
        }
    }
}
