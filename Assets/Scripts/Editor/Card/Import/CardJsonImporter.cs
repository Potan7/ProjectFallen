using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Runtime.Game.Card;
using Runtime.Shared;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace ProjectFallen.Editor.Card.Import
{
    internal static class CardJsonImporter
    {
        public const string SourceFolder = "Assets/GameData/CardPacks";
        public const string GeneratedFolder = "Assets/Generated/CardData";
        public const string ManifestAssetPath =
            GeneratedFolder + "/CardCatalogManifest.asset";

        private const string MetadataFileName = "pack.json";
        private const string CardsFolderName = "cards";

        private static readonly JsonSerializer Serializer = JsonSerializer.Create(
            new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
            });

        public static CardJsonImportReport ValidateAll()
        {
            var report = new CardJsonImportReport();
            List<LoadedCardPackJson> packs = LoadAllPacks(report);
            if (report.Succeeded)
                CardJsonValidator.Validate(packs, report);

            if (report.Succeeded)
                report.AddMessage($"{packs.Count}개 데이터팩의 JSON 검증을 완료했습니다.");

            return report;
        }

        public static CardJsonImportReport ImportAll()
        {
            var report = new CardJsonImportReport();
            List<LoadedCardPackJson> packs = LoadAllPacks(report);
            if (report.Succeeded)
                CardJsonValidator.Validate(packs, report);
            if (!report.Succeeded)
                return report;

            // 모든 팩을 먼저 검증하여 실패한 Import가 기존 생성물을 일부만 갱신하지 않게 합니다.
            EnsureAssetFolder(GeneratedFolder);
            packs.Sort((left, right) =>
                string.CompareOrdinal(left.PackName, right.PackName));

            var generatedSheets = new List<CardDataSheet>(packs.Count);
            for (int i = 0; i < packs.Count; i++)
            {
                CardDataSheet sheet = ImportPack(packs[i], report);
                if (sheet == null)
                    return report;

                generatedSheets.Add(sheet);
            }

            CardCatalogManifest manifest =
                ImportManifest(packs, report);
            if (manifest == null)
                return report;

            ConfigureAddressables(generatedSheets, manifest, packs, report);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            CardDataSheetIdValidator.Invalidate();
            report.AddMessage("CardDataSheet와 카드 카탈로그 Manifest를 갱신했습니다.");
            return report;
        }

        private static List<LoadedCardPackJson> LoadAllPacks(
            CardJsonImportReport report)
        {
            var packs = new List<LoadedCardPackJson>();
            string sourceAbsolutePath = ToAbsolutePath(SourceFolder);
            if (!Directory.Exists(sourceAbsolutePath))
            {
                report.AddError($"데이터팩 폴더가 없습니다: {SourceFolder}");
                return packs;
            }

            string[] packDirectories = Directory.GetDirectories(sourceAbsolutePath);
            Array.Sort(packDirectories, StringComparer.Ordinal);
            for (int i = 0; i < packDirectories.Length; i++)
            {
                string packName = Path.GetFileName(packDirectories[i]);
                string packAssetPath = $"{SourceFolder}/{packName}";
                LoadedCardPackJson pack =
                    LoadPack(packDirectories[i], packAssetPath, packName, report);
                if (pack != null)
                    packs.Add(pack);
            }

            if (packs.Count == 0)
                report.AddError($"{SourceFolder}에 데이터팩 폴더가 없습니다.");

            return packs;
        }

        private static LoadedCardPackJson LoadPack(
            string packAbsolutePath,
            string packAssetPath,
            string packName,
            CardJsonImportReport report)
        {
            string metadataAbsolutePath =
                Path.Combine(packAbsolutePath, MetadataFileName);
            if (!File.Exists(metadataAbsolutePath))
            {
                report.AddError($"{packAssetPath}/{MetadataFileName} 파일이 없습니다.");
                return null;
            }

            CardPackJson metadata;
            try
            {
                metadata = JsonConvert.DeserializeObject<CardPackJson>(
                    File.ReadAllText(metadataAbsolutePath),
                    new JsonSerializerSettings
                    {
                        MissingMemberHandling = MissingMemberHandling.Error,
                    });
            }
            catch (Exception exception)
            {
                report.AddError(
                    $"{packAssetPath}/{MetadataFileName}: {exception.Message}");
                return null;
            }

            if (metadata == null)
            {
                report.AddError($"{packAssetPath}/{MetadataFileName}: 내용이 비어 있습니다.");
                return null;
            }

            var pack = new LoadedCardPackJson(packAssetPath, packName, metadata);
            string cardsAbsolutePath =
                Path.Combine(packAbsolutePath, CardsFolderName);
            if (!Directory.Exists(cardsAbsolutePath))
            {
                report.AddError($"{packAssetPath}/{CardsFolderName} 폴더가 없습니다.");
                return pack;
            }

            string[] jsonFiles =
                Directory.GetFiles(cardsAbsolutePath, "*.json", SearchOption.AllDirectories);
            Array.Sort(jsonFiles, StringComparer.Ordinal);
            for (int i = 0; i < jsonFiles.Length; i++)
            {
                LoadCardFile(
                    pack,
                    cardsAbsolutePath,
                    jsonFiles[i],
                    report);
            }

            return pack;
        }

        private static void LoadCardFile(
            LoadedCardPackJson pack,
            string cardsAbsolutePath,
            string jsonAbsolutePath,
            CardJsonImportReport report)
        {
            string relativePath = Path.GetRelativePath(
                    cardsAbsolutePath,
                    jsonAbsolutePath)
                .Replace('\\', '/');
            string sourceAssetPath =
                $"{pack.PackFolderAssetPath}/{CardsFolderName}/{relativePath}";
            string directoryPart = Path.GetDirectoryName(relativePath)?
                .Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(directoryPart))
            {
                report.AddError(
                    $"{sourceAssetPath}: cards 바로 아래가 아닌 카테고리 폴더 안에 두어야 합니다.");
                return;
            }

            string category = directoryPart.Split('/')[0];
            JToken root;
            try
            {
                root = JToken.Parse(File.ReadAllText(jsonAbsolutePath));
            }
            catch (Exception exception)
            {
                report.AddError($"{sourceAssetPath}: {exception.Message}");
                return;
            }

            if (root is JObject objectRoot)
            {
                CardJson card = DeserializeCard(objectRoot, sourceAssetPath, report);
                if (card == null)
                    return;
                if (!string.IsNullOrWhiteSpace(card.id))
                {
                    report.AddError(
                        $"{sourceAssetPath}: 객체형 JSON의 ID는 파일명에서 결정되므로 id 필드를 비워야 합니다.");
                    return;
                }

                string localId = Path.GetFileNameWithoutExtension(jsonAbsolutePath);
                pack.Cards.Add(new LoadedCardJson(
                    sourceAssetPath,
                    category,
                    $"{pack.PackName}:{localId}",
                    card));
                return;
            }

            if (root is not JArray arrayRoot)
            {
                report.AddError($"{sourceAssetPath}: JSON 루트는 객체 또는 배열이어야 합니다.");
                return;
            }

            for (int i = 0; i < arrayRoot.Count; i++)
            {
                if (arrayRoot[i] is not JObject cardObject)
                {
                    report.AddError($"{sourceAssetPath}[{i}]: 카드 객체가 필요합니다.");
                    continue;
                }

                CardJson card =
                    DeserializeCard(cardObject, $"{sourceAssetPath}[{i}]", report);
                if (card == null)
                    continue;
                if (string.IsNullOrWhiteSpace(card.id))
                {
                    report.AddError(
                        $"{sourceAssetPath}[{i}]: 배열형 JSON에는 id 필드가 필요합니다.");
                    continue;
                }

                pack.Cards.Add(new LoadedCardJson(
                    $"{sourceAssetPath}[{i}]",
                    category,
                    $"{pack.PackName}:{card.id}",
                    card));
            }
        }

        private static CardJson DeserializeCard(
            JObject cardObject,
            string location,
            CardJsonImportReport report)
        {
            try
            {
                using JsonReader reader = cardObject.CreateReader();
                return Serializer.Deserialize<CardJson>(reader);
            }
            catch (Exception exception)
            {
                report.AddError($"{location}: {exception.Message}");
                return null;
            }
        }

        private static CardDataSheet ImportPack(
            LoadedCardPackJson pack,
            CardJsonImportReport report)
        {
            string assetPath = $"{GeneratedFolder}/{pack.PackName}.asset";
            CardDataSheet sheet =
                AssetDatabase.LoadAssetAtPath<CardDataSheet>(assetPath);
            bool isNew = sheet == null;
            if (isNew)
            {
                sheet = ScriptableObject.CreateInstance<CardDataSheet>();
                AssetDatabase.CreateAsset(sheet, assetPath);
                report.CreatedAssetCount++;
            }
            else
            {
                Undo.RecordObject(sheet, "Import Card Data Pack");
                report.UpdatedAssetCount++;
            }

            pack.Cards.Sort((left, right) =>
                string.CompareOrdinal(left.NamespaceId, right.NamespaceId));
            sheet.dataPackName = pack.PackName;
            sheet.dataPackVersion = pack.Metadata.version;
            sheet.cards.Clear();
            for (int i = 0; i < pack.Cards.Count; i++)
                sheet.cards.Add(CreateCardData(pack.Cards[i]));

            ConfigureSerializedRules(sheet, pack);
            EditorUtility.SetDirty(sheet);
            report.ImportedCardCount += sheet.cards.Count;
            return sheet;
        }

        private static CardData CreateCardData(LoadedCardJson loaded)
        {
            CardJson source = loaded.Data;
            CardJsonValidator.TryParseEnum(source.type, out CardType cardType);
            CardJsonValidator.TryParseEnum(
                source.actionCardLimitBehavior,
                out ActionCardLimitBehavior actionCardLimitBehavior);
            var card = new CardData
            {
                namespaceId = loaded.NamespaceId,
                category = loaded.Category,
                pools = source.pools != null
                    ? new List<string>(source.pools)
                    : new List<string>(),
                cardName = source.name,
                cardDescription = source.description,
                cardDetailedDescription = source.detailedDescription,
                cardLogDescription = source.logDescription,
                cardType = cardType,
                actionCardLimitBehavior = actionCardLimitBehavior,
                skipCounterResponse = source.skipCounterResponse,
                concealUseAnnouncement = source.concealUseAnnouncement,
                cardImage = string.IsNullOrWhiteSpace(source.imageAssetPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<Sprite>(source.imageAssetPath),
                useConditions = new List<CardCondition>(),
                useEffects = new List<CardEffect>(),
                responseTarget = ParseResponseTarget(source.responseTarget),
                responseConditions = new List<CardResponseCondition>(),
                responseEffects = new List<CardResponseEffect>(),
                trapDefinition = new TrapDefinition(),
            };

            if (source.conditions != null)
            {
                for (int i = 0; i < source.conditions.Count; i++)
                {
                    card.useConditions.Add(
                        CardJsonRuleFactory.CreateCondition(source.conditions[i]));
                }
            }

            card.targetSelector = CardJsonRuleFactory.CreateTarget(source.target);
            for (int i = 0; i < source.effects.Count; i++)
                card.useEffects.Add(CardJsonRuleFactory.CreateEffect(source.effects[i]));

            for (int i = 0; i < source.responseConditions.Count; i++)
            {
                card.responseConditions.Add(
                    CardJsonRuleFactory.CreateResponseCondition(
                        source.responseConditions[i]));
            }

            for (int i = 0; i < source.responseEffects.Count; i++)
            {
                card.responseEffects.Add(
                    CardJsonRuleFactory.CreateResponseEffect(source.responseEffects[i]));
            }

            if (cardType != CardType.Trap || source.trap == null)
                return card;

            TrapJson trap = source.trap;
            card.trapDefinition.binding =
                CardJsonRuleFactory.CreateBinding(trap.binding);
            card.trapDefinition.triggerCondition =
                CardJsonRuleFactory.CreateTrigger(trap.trigger);
            card.trapDefinition.activationEffects.Clear();
            for (int i = 0; i < trap.activationEffects.Count; i++)
            {
                card.trapDefinition.activationEffects.Add(
                    CardJsonRuleFactory.CreateEffect(trap.activationEffects[i]));
            }

            CardJsonValidator.TryParseEnum(
                trap.consumePolicy,
                out TrapConsumePolicy consumePolicy);
            card.trapDefinition.consumePolicy = consumePolicy;
            CardJsonValidator.TryParseEnum(
                trap.visibility,
                out TrapVisibility visibility);
            card.trapDefinition.visibility = visibility;
            card.trapDefinition.activationCount = trap.activationCount;
            card.trapDefinition.priority = trap.priority;
            return card;
        }

        private static CardResponseTarget ParseResponseTarget(string value)
        {
            CardJsonValidator.TryParseEnum(value, out CardResponseTarget target);
            return target;
        }

        private static void ConfigureSerializedRules(
            CardDataSheet sheet,
            LoadedCardPackJson pack)
        {
            var serializedSheet = new SerializedObject(sheet);
            serializedSheet.Update();
            SerializedProperty cards = serializedSheet.FindProperty("cards");
            for (int cardIndex = 0; cardIndex < pack.Cards.Count; cardIndex++)
            {
                LoadedCardJson loaded = pack.Cards[cardIndex];
                SerializedProperty card = cards.GetArrayElementAtIndex(cardIndex);
                ConfigureEffectList(
                    card.FindPropertyRelative("useEffects"),
                    loaded.Data.effects);

                if (loaded.Data.trap == null)
                    continue;

                SerializedProperty trap =
                    card.FindPropertyRelative("trapDefinition");
                CardJsonRuleFactory.ConfigureTrigger(
                    trap.FindPropertyRelative("triggerCondition"),
                    loaded.Data.trap.trigger);
                ConfigureEffectList(
                    trap.FindPropertyRelative("activationEffects"),
                    loaded.Data.trap.activationEffects);
            }

            serializedSheet.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureEffectList(
            SerializedProperty effects,
            IReadOnlyList<CardRuleJson> source)
        {
            for (int i = 0; i < source.Count; i++)
            {
                CardJsonRuleFactory.ConfigureEffect(
                    effects.GetArrayElementAtIndex(i),
                    source[i]);
            }
        }

        private static CardCatalogManifest ImportManifest(
            IReadOnlyList<LoadedCardPackJson> packs,
            CardJsonImportReport report)
        {
            CardCatalogManifest manifest =
                AssetDatabase.LoadAssetAtPath<CardCatalogManifest>(ManifestAssetPath);
            if (manifest == null)
            {
                manifest = ScriptableObject.CreateInstance<CardCatalogManifest>();
                AssetDatabase.CreateAsset(manifest, ManifestAssetPath);
                report.CreatedAssetCount++;
            }
            else
            {
                Undo.RecordObject(manifest, "Import Card Catalog Manifest");
                report.UpdatedAssetCount++;
            }

            manifest.schemaVersion = CardJsonValidator.CurrentSchemaVersion;
            manifest.cardCount = 0;
            manifest.dataPacks.Clear();
            var catalogBuilder = new StringBuilder();
            for (int i = 0; i < packs.Count; i++)
            {
                LoadedCardPackJson pack = packs[i];
                string canonicalPack = BuildCanonicalPack(pack);
                string packHash = ComputeSha256Hex(canonicalPack);
                manifest.dataPacks.Add(new CardPackManifestEntry
                {
                    DataPackName = pack.PackName,
                    Version = pack.Metadata.version,
                    ContentHash = packHash,
                });
                manifest.cardCount += pack.Cards.Count;
                catalogBuilder.Append(pack.PackName)
                    .Append('|')
                    .Append(pack.Metadata.version)
                    .Append('|')
                    .Append(packHash)
                    .Append('\n');
            }

            manifest.catalogHash = ComputeCatalogHash(catalogBuilder.ToString());
            EditorUtility.SetDirty(manifest);
            return manifest;
        }

        private static string BuildCanonicalPack(LoadedCardPackJson pack)
        {
            var builder = new StringBuilder();
            builder.Append(pack.PackName)
                .Append('|')
                .Append(pack.Metadata.version)
                .Append('\n');
            for (int i = 0; i < pack.Cards.Count; i++)
            {
                LoadedCardJson card = pack.Cards[i];
                builder.Append(card.NamespaceId)
                    .Append('|')
                    .Append(card.Category)
                    .Append('|')
                    .Append(JsonConvert.SerializeObject(card.Data, Formatting.None))
                    .Append('\n');
            }

            return builder.ToString();
        }

        private static string ComputeSha256Hex(string value)
        {
            using SHA256 sha256 = SHA256.Create();
            byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
            var builder = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                builder.Append(bytes[i].ToString("x2"));
            return builder.ToString();
        }

        private static CardCatalogHash ComputeCatalogHash(string value)
        {
            using SHA256 sha256 = SHA256.Create();
            byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(value));
            return new CardCatalogHash
            {
                Part0 = ReadUInt64BigEndian(bytes, 0),
                Part1 = ReadUInt64BigEndian(bytes, 8),
                Part2 = ReadUInt64BigEndian(bytes, 16),
                Part3 = ReadUInt64BigEndian(bytes, 24),
            };
        }

        private static ulong ReadUInt64BigEndian(byte[] bytes, int offset)
        {
            ulong value = 0;
            for (int i = 0; i < 8; i++)
                value = (value << 8) | bytes[offset + i];
            return value;
        }

        private static void ConfigureAddressables(
            IReadOnlyList<CardDataSheet> sheets,
            CardCatalogManifest manifest,
            IReadOnlyList<LoadedCardPackJson> packs,
            CardJsonImportReport report)
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                report.AddError("Addressables Settings를 찾을 수 없습니다.");
                return;
            }

            for (int i = 0; i < sheets.Count; i++)
            {
                RegisterAddressable(
                    settings,
                    AssetDatabase.GetAssetPath(sheets[i]),
                    CardDataSheet.AddressableLabel);
            }

            RegisterAddressable(
                settings,
                AssetDatabase.GetAssetPath(manifest),
                CardCatalogManifest.AddressableLabel);

            // 신규 카탈로그가 완성된 뒤에만 기존 수동 Sheet의 로딩 라벨을 제거합니다.
            for (int packIndex = 0; packIndex < packs.Count; packIndex++)
            {
                List<string> legacyPaths = packs[packIndex].Metadata.legacyAssetPaths;
                if (legacyPaths == null)
                    continue;
                for (int pathIndex = 0; pathIndex < legacyPaths.Count; pathIndex++)
                {
                    string guid = AssetDatabase.AssetPathToGUID(legacyPaths[pathIndex]);
                    if (string.IsNullOrWhiteSpace(guid))
                        continue;
                    AddressableAssetEntry entry = settings.FindAssetEntry(guid);
                    entry?.SetLabel(CardDataSheet.AddressableLabel, false, true);
                }
            }
        }

        private static void RegisterAddressable(
            AddressableAssetSettings settings,
            string assetPath,
            string label)
        {
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            AddressableAssetEntry entry =
                settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
            entry.address = assetPath;
            entry.SetLabel(label, true, true);
        }

        private static void EnsureAssetFolder(string assetFolder)
        {
            string[] segments = assetFolder.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, segments[i]);
                current = next;
            }
        }

        private static string ToAbsolutePath(string assetPath)
        {
            return Path.GetFullPath(assetPath);
        }
    }
}
