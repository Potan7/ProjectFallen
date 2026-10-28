using System;
using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.Serialization;
using System.IO;
using UnityEngine;

namespace Runtime.Game.Card.Packs
{
    public static class CardJsonValidator
    {
        public const int CurrentSchemaVersion = 1;

        private static readonly HashSet<string> ConditionKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "always", "selectedPlayerIsOther", "cooperationReady",
                "atStartTile",
            };
        private static readonly HashSet<string> TargetKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "self", "selectedPlayer", "selectedBoardTile", "dicePrediction",
                "potatoDirection",
            };
        private static readonly HashSet<string> EffectKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "move", "drawCard", "armTrap", "overrideDiceResult",
                "teleportToCaster", "discardRandomCard",
                "reverseNextDiceMovement", "enableAutoDraftPick",
                "armCantGo", "armGamble", "reactivateLastNeutralizedTrap",
                "preserveAndDuplicateLandedTrap", "discardMatchingAllOthers",
                "resolveCooperation", "armPopstar", "retreatByEmoteCount",
                "stealRandomHostCard", "armToiletGhost",
                "resolvePrisonersDilemma", "armEvenTile",
                "stealTargetPlayerCard",
                "greatDepression", "armLawless", "armRedButton", "movePotato",
            };
        private static readonly HashSet<string> DelayedTrapEffectKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "armToiletGhost",
            };
        private static readonly HashSet<string> ResponseConditionKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "anyCard", "rootCardTargetsResponder", "rootIsTrapTrigger",
            };
        private static readonly HashSet<string> ResponseEffectKinds =
            new(StringComparer.OrdinalIgnoreCase) { "cancelCard", "redirectCard" };
        private static readonly HashSet<string> BindingKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "selectedPlayer", "global", "selectedBoardTile",
            };
        private static readonly HashSet<string> TriggerKinds =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "playerLandedOnBoundTile", "diceRollRange",
                "playerLandedOnArmedTileTrap", "cardDiscarded",
            };

        public static void Validate(
            IReadOnlyList<LoadedCardPackJson> packs,
            CardJsonImportReport report)
        {
            var sourceByNamespace =
                new Dictionary<string, string>(StringComparer.Ordinal);
            var namespaceByHash = new Dictionary<ulong, string>();
            var packNames = new HashSet<string>(StringComparer.Ordinal);

            for (int packIndex = 0; packIndex < packs.Count; packIndex++)
            {
                LoadedCardPackJson pack = packs[packIndex];
                if (!packNames.Add(pack.PackName)) report.AddError("Duplicate card pack: " + pack.PackName);
                ValidatePack(pack, report);
                for (int cardIndex = 0; cardIndex < pack.Cards.Count; cardIndex++)
                {
                    LoadedCardJson card = pack.Cards[cardIndex];
                    ValidateCard(card, pack.PackFolderAssetPath, report);
                    ValidateUniqueNamespace(
                        card,
                        sourceByNamespace,
                        report);
                    ValidateUniqueNetworkHash(
                        card,
                        namespaceByHash,
                        report);
                }
            }
            ValidateDrawPools(packs, report);
        }

        private static void ValidateDrawPools(IReadOnlyList<LoadedCardPackJson> packs, CardJsonImportReport report)
        {
            var sizes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pack in packs)
                foreach (var card in pack.Cards)
                    foreach (string pool in card.Data.pools ?? new List<string>())
                        if (!string.IsNullOrEmpty(pool)) sizes[pool] = sizes.TryGetValue(pool, out int size) ? size + 1 : 1;
            foreach (var pack in packs)
                foreach (var card in pack.Cards)
                {
                    Check(card.Data.effects, card.SourceAssetPath);
                    Check(card.Data.trap?.activationEffects, card.SourceAssetPath);
                }
            void Check(IReadOnlyList<CardRuleJson> effects, string location)
            {
                if (effects == null) return;
                foreach (var effect in effects)
                    if (string.Equals(effect?.kind, "drawCard", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrEmpty(effect.drawPool) || !sizes.TryGetValue(effect.drawPool, out int size))
                            report.AddError($"{location}: Unknown or empty drawPool '{effect.drawPool}'.");
                        else if (effect.useDraft && size < effect.draftCandidateCount)
                            report.AddError($"{location}: drawPool '{effect.drawPool}' has {size} cards; draft needs {effect.draftCandidateCount}.");
                    }
            }
        }

        private static void ValidatePack(
            LoadedCardPackJson pack,
            CardJsonImportReport report)
        {
            if (!IsValidIdPart(pack.PackName))
            {
                report.AddError(
                    $"{pack.PackFolderAssetPath}: 데이터팩 폴더명에는 소문자 영문, " +
                    "숫자, '-', '_'만 사용할 수 있습니다.");
            }

            if (pack.Metadata.schemaVersion != CurrentSchemaVersion)
            {
                report.AddError(
                    $"{pack.PackFolderAssetPath}/pack.json: 지원하지 않는 " +
                    $"schemaVersion {pack.Metadata.schemaVersion}입니다.");
            }

            if (pack.Metadata.version < 1)
            {
                report.AddError(
                    $"{pack.PackFolderAssetPath}/pack.json: version은 1 이상이어야 합니다.");
            }

            if (pack.Cards.Count == 0)
                report.AddError($"{pack.PackFolderAssetPath}: 카드가 없습니다.");

        }

        private static void ValidateUniqueNamespace(
            LoadedCardJson card,
            Dictionary<string, string> sourceByNamespace,
            CardJsonImportReport report)
        {
            if (sourceByNamespace.TryGetValue(
                    card.NamespaceId,
                    out string previousSource))
            {
                report.AddError(
                    $"{card.SourceAssetPath}: Namespace ID '{card.NamespaceId}'가 " +
                    $"{previousSource}와 중복됩니다.");
                return;
            }

            sourceByNamespace.Add(card.NamespaceId, card.SourceAssetPath);
        }

        private static void ValidateUniqueNetworkHash(
            LoadedCardJson card,
            Dictionary<ulong, string> namespaceByHash,
            CardJsonImportReport report)
        {
            ulong hash = CardNetworkIdUtility.Create(card.NamespaceId).Value;
            if (namespaceByHash.TryGetValue(
                    hash,
                    out string conflictingNamespace) &&
                !string.Equals(
                    conflictingNamespace,
                    card.NamespaceId,
                    StringComparison.Ordinal))
            {
                string warning =
                    $"Network card hash collision {hash:X16}: " +
                    $"{conflictingNamespace} <-> {card.NamespaceId}. " +
                    "충돌한 카드 ID를 수정해야 합니다.";
                Debug.LogWarning(warning);
                report.AddError(warning);
                return;
            }

            namespaceByHash[hash] = card.NamespaceId;
        }

        private static void ValidateCard(
            LoadedCardJson loaded,
            string packFolder,
            CardJsonImportReport report)
        {
            CardJson card = loaded.Data;
            string location = $"{loaded.SourceAssetPath} ({loaded.NamespaceId})";
            if (card == null)
            {
                report.AddError($"{location}: 카드 데이터가 null입니다.");
                return;
            }

            int separatorIndex = loaded.NamespaceId.IndexOf(':');
            string localId = separatorIndex >= 0
                ? loaded.NamespaceId.Substring(separatorIndex + 1)
                : string.Empty;
            if (!IsValidIdPart(localId))
                report.AddError($"{location}: 카드 ID 형식이 잘못되었습니다.");
            if (!IsValidIdPart(loaded.Category))
                report.AddError($"{location}: 카테고리 폴더명 형식이 잘못되었습니다.");
            if (string.IsNullOrWhiteSpace(card.name))
                report.AddError($"{location}: name이 필요합니다.");
            if (string.IsNullOrWhiteSpace(card.logDescription))
                report.AddError($"{location}: logDescription이 필요합니다.");

            var uniquePools = new HashSet<string>(StringComparer.Ordinal);
            if (card.pools != null)
            {
                for (int poolIndex = 0; poolIndex < card.pools.Count; poolIndex++)
                {
                    string poolId = card.pools[poolIndex];
                    if (!IsValidIdPart(poolId))
                        report.AddError($"{location}: 잘못된 카드 풀 ID '{poolId}'입니다.");
                    else if (!uniquePools.Add(poolId))
                        report.AddError($"{location}: 카드 풀 '{poolId}'이 중복되었습니다.");
                }
            }

            if (!TryParseEnum(card.type, out CardType cardType))
                report.AddError($"{location}: 지원하지 않는 type '{card.type}'입니다.");
            if (!TryParseEnum(
                    card.actionCardLimitBehavior,
                    out ActionCardLimitBehavior limitBehavior))
            {
                report.AddError(
                    $"{location}: actionCardLimitBehavior이 잘못되었습니다.");
            }
            try
            {
                string imagePath = CardPackLoader.ResolveImagePath(packFolder, card);
                if (imagePath != null && !File.Exists(imagePath))
                    report.AddError($"{location}: Image does not exist: {imagePath}");
            }
            catch (Exception exception) { report.AddError($"{location}: {exception.Message}"); }

            ValidateRule(card.target, TargetKinds, "target", location, report);
            ValidateRules(card.conditions, ConditionKinds, "conditions", location, report);
            ValidateRules(card.effects, EffectKinds, "effects", location, report);
            ValidateRules(
                card.responseConditions,
                ResponseConditionKinds,
                "responseConditions",
                location,
                report);
            ValidateRules(
                card.responseEffects,
                ResponseEffectKinds,
                "responseEffects",
                location,
                report);
            ValidateEffectValues(card.effects, location, report);
            if (cardType != CardType.Counter &&
                (card.effects == null || card.effects.Count == 0) &&
                card.actionCardLimitChange == 0 && limitBehavior != ActionCardLimitBehavior.DisableForTurn)
                report.AddError($"{location}: effects가 하나 이상 필요합니다.");

            if (cardType == CardType.Counter)
            {
                if (card.actionCardLimitChange != 0)
                    report.AddError($"{location}: Counter 카드에는 actionCardLimitChange를 지정할 수 없습니다.");
                if (!TryParseEnum(card.responseTarget, out CardResponseTarget _))
                    report.AddError($"{location}: responseTarget이 잘못되었습니다.");
                if (card.responseConditions == null || card.responseConditions.Count == 0)
                    report.AddError($"{location}: Counter 카드에는 responseConditions가 필요합니다.");
                if (card.responseEffects == null || card.responseEffects.Count == 0)
                    report.AddError($"{location}: Counter 카드에는 responseEffects가 필요합니다.");
            }
            else if ((card.responseConditions?.Count ?? 0) > 0 ||
                     (card.responseEffects?.Count ?? 0) > 0)
            {
                report.AddError($"{location}: 대응 규칙은 Counter 카드에서만 사용합니다.");
            }

            if (cardType == CardType.Trap)
            {
                if (ContainsKind(card.effects, "armTrap"))
                    ValidateTrap(card.trap, location, report);
                else if (!ContainsAnyKind(card.effects, DelayedTrapEffectKinds))
                    report.AddError($"{location}: Trap 카드에는 지연 발동 효과가 필요합니다.");
                else if (card.trap != null)
                    report.AddError($"{location}: trap 데이터에는 armTrap 효과가 필요합니다.");
            }
            else if (card.trap != null || ContainsKind(card.effects, "armTrap"))
            {
                report.AddError(
                    $"{location}: trap 데이터와 armTrap 효과는 Trap 카드에서만 사용합니다.");
            }
        }

        private static void ValidateTrap(
            TrapJson trap,
            string location,
            CardJsonImportReport report)
        {
            if (trap == null)
            {
                report.AddError($"{location}: trap 데이터가 필요합니다.");
                return;
            }

            ValidateRule(trap.binding, BindingKinds, "trap.binding", location, report);
            ValidateRule(trap.trigger, TriggerKinds, "trap.trigger", location, report);
            ValidateRules(
                trap.activationEffects,
                EffectKinds,
                "trap.activationEffects",
                location,
                report);
            ValidateEffectValues(trap.activationEffects, $"{location} trap", report);
            if (trap.activationEffects == null || trap.activationEffects.Count == 0)
                report.AddError($"{location}: trap.activationEffects가 필요합니다.");
            if (trap.activationCount < 1)
                report.AddError($"{location}: activationCount는 1 이상이어야 합니다.");
            if (!TryParseEnum(trap.consumePolicy, out TrapConsumePolicy _))
                report.AddError($"{location}: consumePolicy가 잘못되었습니다.");
            if (!TryParseEnum(trap.visibility, out TrapVisibility _))
                report.AddError($"{location}: visibility가 잘못되었습니다.");
        }

        private static void ValidateEffectValues(
            IReadOnlyList<CardRuleJson> effects,
            string location,
            CardJsonImportReport report)
        {
            if (effects == null)
                return;

            for (int i = 0; i < effects.Count; i++)
            {
                CardRuleJson effect = effects[i];
                if (effect == null || string.IsNullOrWhiteSpace(effect.kind))
                    continue;

                if (effect.kind.Equals("move", StringComparison.OrdinalIgnoreCase) &&
                    !TryParseEnum(effect.movementType, out MovementType _))
                {
                    report.AddError(
                        $"{location} effects[{i}]: movementType이 잘못되었습니다.");
                }

                if (effect.kind.Equals("drawCard", StringComparison.OrdinalIgnoreCase))
                    ValidateDrawEffect(effect, i, location, report);

                if (effect.kind.Equals(
                        "discardRandomCard",
                        StringComparison.OrdinalIgnoreCase) &&
                    effect.count < 1)
                {
                    report.AddError(
                        $"{location} effects[{i}]: count는 1 이상이어야 합니다.");
                }

                if (effect.kind.Equals(
                        "teleportToCaster",
                        StringComparison.OrdinalIgnoreCase) &&
                    !effect.triggerTraps)
                {
                    report.AddError(
                        $"{location} effects[{i}]: 순간이동은 triggerTraps=true만 지원합니다.");
                }

                if (effect.kind.Equals(
                        "overrideDiceResult",
                        StringComparison.OrdinalIgnoreCase) &&
                    effect.value is < 1 or > 6)
                {
                    report.AddError(
                        $"{location} effects[{i}]: 주사위 값은 1~6이어야 합니다.");
                }
            }
        }

        private static void ValidateDrawEffect(
            CardRuleJson effect,
            int index,
            string location,
            CardJsonImportReport report)
        {
            if (effect.drawCount < 1)
            {
                report.AddError(
                    $"{location} effects[{index}]: drawCount는 1 이상이어야 합니다.");
            }

            if (!IsValidIdPart(effect.drawPool))
            {
                report.AddError(
                    $"{location} effects[{index}]: 올바른 drawPool이 필요합니다.");
                return;
            }

            if (effect.useDraft && effect.draftCandidateCount < 2)
            {
                report.AddError(
                    $"{location} effects[{index}]: 드래프트 후보는 2장 이상이어야 합니다.");
            }
        }

        private static void ValidateRules(
            IReadOnlyList<CardRuleJson> rules,
            HashSet<string> supportedKinds,
            string fieldName,
            string location,
            CardJsonImportReport report)
        {
            if (rules == null)
                return;
            for (int i = 0; i < rules.Count; i++)
            {
                ValidateRule(
                    rules[i],
                    supportedKinds,
                    $"{fieldName}[{i}]",
                    location,
                    report);
            }
        }

        private static void ValidateRule(
            CardRuleJson rule,
            HashSet<string> supportedKinds,
            string fieldName,
            string location,
            CardJsonImportReport report)
        {
            if (rule == null || string.IsNullOrWhiteSpace(rule.kind))
            {
                report.AddError($"{location}: {fieldName}.kind가 필요합니다.");
                return;
            }

            if (!supportedKinds.Contains(rule.kind))
            {
                report.AddError(
                    $"{location}: {fieldName} kind '{rule.kind}'는 지원하지 않습니다.");
            }

            if (rule.kind.Equals("diceRollRange", StringComparison.OrdinalIgnoreCase) &&
                (rule.minimum is < 1 or > 6 ||
                 rule.maximum is < 1 or > 6 ||
                 rule.minimum > rule.maximum))
            {
                report.AddError(
                    $"{location}: 주사위 범위는 1~6이며 minimum이 maximum 이하여야 합니다.");
            }
        }

        public static bool TryParseEnum<T>(string value, out T result)
            where T : struct
        {
            return Enum.TryParse(value, true, out result) &&
                   Enum.IsDefined(typeof(T), result);
        }

        private static bool ContainsKind(
            IReadOnlyList<CardRuleJson> rules,
            string expectedKind)
        {
            if (rules == null)
                return false;
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i] != null &&
                    string.Equals(
                        rules[i].kind,
                        expectedKind,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsAnyKind(
            IReadOnlyList<CardRuleJson> rules,
            HashSet<string> expectedKinds)
        {
            if (rules == null)
                return false;
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i] != null && expectedKinds.Contains(rules[i].kind))
                    return true;
            }

            return false;
        }

        public static bool IsValidIdPart(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;
            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                bool isLetter = character is >= 'a' and <= 'z';
                bool isDigit = character is >= '0' and <= '9';
                if (!isLetter &&
                    !isDigit &&
                    character != '-' &&
                    character != '_')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
