using System;
using System.IO;
using Runtime.Game.Card;
using Runtime.Game.Card.Packs;
using Runtime.Shared;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;

namespace ProjectFallen.Editor.Card.Import
{
    internal static class CardJsonImporter
    {
        public const string SourceFolder = "Assets/GameData/CardPacks";
        public const string GeneratedFolder = "Assets/Generated/CardData";
        public const string ManifestAssetPath = GeneratedFolder + "/CardCatalogManifest.asset";

        public static CardJsonImportReport ValidateAll()
        {
            var report = new CardJsonImportReport();
            try
            {
                using var catalog = CardPackLoader.Load(new[] { Path.GetFullPath(SourceFolder) });
                report.ImportedCardCount = catalog.Cards.Count;
                report.AddMessage($"Validated {catalog.Cards.Count} cards in {catalog.Packs.Count} JSON packs. Runtime does not require Import All.");
            }
            catch (Exception exception) { report.AddError(exception.Message); }
            return report;
        }

        // Retain the old menu for inspecting generated assets; gameplay reads JSON directly.
        public static CardJsonImportReport ImportAll()
        {
            var report = ValidateAll();
            if (!report.Succeeded) return report;
            var packs = CardPackLoader.ReadPacks(new[] { Path.GetFullPath(SourceFolder) }, report);
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) { report.AddError("Addressables Settings not found."); return report; }
            EnsureFolder(GeneratedFolder);
            foreach (var pack in packs)
            {
                string path = $"{GeneratedFolder}/{pack.PackName}.asset";
                var sheet = AssetDatabase.LoadAssetAtPath<CardDataSheet>(path);
                if (AssetDatabase.LoadMainAssetAtPath(path) != null && sheet == null)
                { report.AddError("Output path is occupied: " + path); return report; }
                if (sheet == null)
                {
                    sheet = ScriptableObject.CreateInstance<CardDataSheet>();
                    AssetDatabase.CreateAsset(sheet, path);
                    report.CreatedAssetCount++;
                }
                else { Undo.RecordObject(sheet, "Update card preview cache"); report.UpdatedAssetCount++; }
                sheet.dataPackName = pack.PackName;
                sheet.dataPackVersion = pack.Metadata.version;
                sheet.cards.Clear();
                pack.Cards.Sort((a, b) => string.CompareOrdinal(a.NamespaceId, b.NamespaceId));
                foreach (var loaded in pack.Cards)
                {
                    var card = CardPackLoader.CreateCardData(loaded);
                    string image = CardPackLoader.ResolveImagePath(pack.PackFolderAssetPath, loaded.Data);
                    if (image != null)
                    {
                        string relative = Path.GetRelativePath(Path.GetFullPath("."), image).Replace('\\', '/');
                        card.cardImage = AssetDatabase.LoadAssetAtPath<Sprite>(relative);
                    }
                    sheet.cards.Add(card);
                }
                EditorUtility.SetDirty(sheet);
                var entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), settings.DefaultGroup);
                entry.SetLabel(CardDataSheet.AddressableLabel, true, true);
            }
            using (var catalog = CardPackLoader.Load(new[] { Path.GetFullPath(SourceFolder) }))
            {
                var manifest = AssetDatabase.LoadAssetAtPath<CardCatalogManifest>(ManifestAssetPath);
                if (manifest == null)
                {
                    manifest = ScriptableObject.CreateInstance<CardCatalogManifest>();
                    AssetDatabase.CreateAsset(manifest, ManifestAssetPath);
                }
                manifest.schemaVersion = CardJsonValidator.CurrentSchemaVersion;
                manifest.cardCount = catalog.Cards.Count;
                manifest.catalogHash = catalog.Hash;
                manifest.dataPacks.Clear();
                manifest.dataPacks.AddRange(catalog.Packs);
                EditorUtility.SetDirty(manifest);
            }
            AssetDatabase.SaveAssets();
            CardDataSheetIdValidator.Invalidate();
            return report;
        }

        private static void EnsureFolder(string path)
        {
            string current = "Assets";
            foreach (string part in path.Substring("Assets/".Length).Split('/'))
            {
                string child = current + "/" + part;
                if (!AssetDatabase.IsValidFolder(child)) AssetDatabase.CreateFolder(current, part);
                current = child;
            }
        }
    }
}
