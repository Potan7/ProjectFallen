using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Runtime.Shared;
using UnityEngine;

namespace Runtime.Game.Card.Packs
{
    public static class CardPackLoader
    {
        private const string MetadataFileName = "pack.json";
        private const string CardsFolderName = "cards";
        private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            TypeNameHandling = TypeNameHandling.None,
            MaxDepth = 32,
        });

        public static string BuiltInFolder => Application.isEditor
            ? Path.Combine(Application.dataPath, "GameData/CardPacks")
            : Path.Combine(Application.streamingAssetsPath, "CardPacks");
        public static string AdditionalFolder
        {
            get
            {
                string folder = Path.GetDirectoryName(Application.dataPath);
                if (Application.platform == RuntimePlatform.OSXPlayer) folder = Path.GetDirectoryName(folder);
                return Path.GetFullPath(Path.Combine(folder, "CardPacks"));
            }
        }
        public static string[] DefaultFolders => new[] { BuiltInFolder, AdditionalFolder };

        public static List<LoadedCardPackJson> ReadPacks(IEnumerable<string> folders, CardJsonImportReport report)
        {
            var packs = new List<LoadedCardPackJson>();
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string path in Directory.GetDirectories(folder).OrderBy(path => path, StringComparer.Ordinal))
                {
                    try
                    {
                        var pack = LoadPack(path, Path.GetFullPath(path), Path.GetFileName(path), report);
                        if (pack != null) packs.Add(pack);
                    }
                    catch (Exception exception) { report.AddError($"{path}: {exception.Message}"); }
                }
            }
            if (packs.Count == 0) report.AddError("No card packs were found.");
            return packs;
        }

        public static LoadedCardCatalog Load(IEnumerable<string> folders)
        {
            var report = new CardJsonImportReport();
            List<LoadedCardPackJson> packs = ReadPacks(folders, report);
            if (report.Succeeded) CardJsonValidator.Validate(packs, report);
            if (!report.Succeeded) throw new InvalidDataException(report.ToString());

            var catalog = new LoadedCardCatalog();
            var catalogText = new StringBuilder("card-json-v1\n");
            try
            {
                foreach (var pack in packs.OrderBy(pack => pack.PackName, StringComparer.Ordinal))
                {
                    var packText = new StringBuilder().Append(pack.PackName).Append('|').Append(pack.Metadata.version).Append('\n');
                    foreach (var loaded in pack.Cards.OrderBy(card => card.NamespaceId, StringComparer.Ordinal))
                    {
                        CardData card = CreateCardData(loaded);
                        packText.Append(loaded.NamespaceId).Append('|').Append(loaded.Category).Append('|')
                            .Append(JsonConvert.SerializeObject(loaded.Data, Formatting.None)).Append('\n');
                        string imagePath = ResolveImagePath(pack.PackFolderAssetPath, loaded.Data);
                        if (imagePath != null)
                        {
                            byte[] bytes = ReadPng(imagePath);
                            packText.Append(HashHex(bytes)).Append('\n');
                            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                            catalog.Images.Add(texture);
                            if (!ImageConversion.LoadImage(texture, bytes, true))
                                throw new InvalidDataException("Could not decode PNG: " + imagePath);
                            texture.name = loaded.NamespaceId;
                            card.cardImage = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
                            card.cardImage.name = loaded.NamespaceId;
                            // Destroy sprites before the textures they reference.
                            catalog.Images.Insert(0, card.cardImage);
                        }
                        catalog.Cards.Add(card);
                    }
                    string packHash = HashHex(Encoding.UTF8.GetBytes(packText.ToString()));
                    catalog.Packs.Add(new CardPackManifestEntry { DataPackName = pack.PackName, Version = pack.Metadata.version, ContentHash = packHash });
                    catalogText.Append(pack.PackName).Append('|').Append(packHash).Append('\n');
                }
                using var sha = SHA256.Create();
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(catalogText.ToString()));
                catalog.Hash = new CardCatalogHash {
                    Part0 = ReadUInt64(hash, 0), Part1 = ReadUInt64(hash, 8),
                    Part2 = ReadUInt64(hash, 16), Part3 = ReadUInt64(hash, 24)
                };
                return catalog;
            }
            catch { catalog.Dispose(); throw; }
        }

        public static string ResolveImagePath(string packFolder, CardJson card)
        {
            if (!string.IsNullOrWhiteSpace(card.image) && !string.IsNullOrWhiteSpace(card.imageAssetPath))
                throw new InvalidDataException("Use image only; imageAssetPath cannot be combined with image.");
            string relative = string.IsNullOrWhiteSpace(card.image) ? card.imageAssetPath : card.image;
            if (string.IsNullOrWhiteSpace(relative)) return null;
            if (Path.IsPathRooted(relative) || relative.Contains(':'))
                throw new InvalidDataException("Image must be a pack-relative PNG path.");
            string root = Path.GetFullPath(packFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string path = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)));
            var comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!path.StartsWith(root, comparison) || !string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Image must be a PNG inside its card pack: " + relative);
            for (string entry = path; entry != null && entry.Length >= root.Length; entry = Path.GetDirectoryName(entry))
                if ((File.Exists(entry) || Directory.Exists(entry)) && (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Linked image paths are not supported: " + relative);
            return path;
        }

        private static byte[] ReadPng(string path)
        {
            if (new FileInfo(path).Length > 16 * 1024 * 1024)
                throw new InvalidDataException("PNG exceeds 16 MB: " + path);
            byte[] bytes = File.ReadAllBytes(path);
            byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (bytes.Length < 24 || !bytes.Take(8).SequenceEqual(signature))
                throw new InvalidDataException("Invalid PNG: " + path);
            uint width = ReadUInt32(bytes, 16), height = ReadUInt32(bytes, 20);
            if (width == 0 || height == 0 || width > 4096 || height > 4096)
                throw new InvalidDataException("PNG dimensions must be 1–4096 pixels: " + path);
            return bytes;
        }

        private static uint ReadUInt32(byte[] bytes, int offset) =>
            (uint)bytes[offset] << 24 | (uint)bytes[offset + 1] << 16 | (uint)bytes[offset + 2] << 8 | bytes[offset + 3];

        private static ulong ReadUInt64(byte[] bytes, int offset) =>
            (ulong)ReadUInt32(bytes, offset) << 32 | ReadUInt32(bytes, offset + 4);

        private static string HashHex(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static string ReadJson(string path)
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024)
                throw new InvalidDataException("Card JSON exceeds 4 MB: " + path);
            return File.ReadAllText(path);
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
                    ReadJson(metadataAbsolutePath),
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
                root = JToken.Parse(ReadJson(jsonAbsolutePath), new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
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

        public static CardData CreateCardData(LoadedCardJson loaded)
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
                actionCardLimitChange = source.actionCardLimitChange,
                skipCounterResponse = source.skipCounterResponse,
                concealUseAnnouncement = source.concealUseAnnouncement,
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
            for (int i = 0; i < (source.effects?.Count ?? 0); i++)
                card.useEffects.Add(CardJsonRuleFactory.CreateEffect(source.effects[i]));

            for (int i = 0; i < (source.responseConditions?.Count ?? 0); i++)
            {
                card.responseConditions.Add(
                    CardJsonRuleFactory.CreateResponseCondition(
                        source.responseConditions[i]));
            }

            for (int i = 0; i < (source.responseEffects?.Count ?? 0); i++)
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

    }
}
