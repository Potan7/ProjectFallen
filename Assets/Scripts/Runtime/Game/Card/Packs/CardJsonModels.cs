using System;
using System.Collections.Generic;

namespace Runtime.Game.Card.Packs
{
    [Serializable]
    public sealed class CardPackJson
    {
        public int schemaVersion = 1;
        public string displayName;
        public int version = 1;
        public List<string> legacyAssetPaths = new();
    }

    [Serializable]
    public sealed class CardJson
    {
        public string id;
        public string name;
        public string description;
        public string detailedDescription;
        public string logDescription;
        public string type;
        public List<string> pools = new();
        public string image;
        public string imageAssetPath;
        public bool skipCounterResponse;
        public bool concealUseAnnouncement;
        public string actionCardLimitBehavior = "Consume";
        public int actionCardLimitChange;
        public List<CardRuleJson> conditions = new();
        public CardRuleJson target;
        public List<CardRuleJson> effects = new();
        public string responseTarget = "CurrentCard";
        public List<CardRuleJson> responseConditions = new();
        public List<CardRuleJson> responseEffects = new();
        public TrapJson trap;
    }

    [Serializable]
    public sealed class TrapJson
    {
        public CardRuleJson binding;
        public CardRuleJson trigger;
        public List<CardRuleJson> activationEffects = new();
        public string consumePolicy = "OnActivation";
        public string visibility = "OwnerOnly";
        public int activationCount = 1;
        public int priority;
    }

    /// <summary>
    /// 각 kind가 사용하는 필드만 채워 JSON을 런타임 C# 타입명과 분리합니다.
    /// </summary>
    [Serializable]
    public sealed class CardRuleJson
    {
        public string kind;
        public int amount;
        public string movementType;
        public int count = 1;
        public bool triggerTraps;
        public bool triggerTileAction;
        public int drawCount = 1;
        public string drawPool = "effect_draw";
        public bool useDraft;
        public int draftCandidateCount = 3;
        public int value = 1;
        public int minimum = 1;
        public int maximum = 6;
        public bool includeOwner = true;
    }

    public sealed class LoadedCardJson
    {
        public string SourceAssetPath { get; }
        public string Category { get; }
        public string NamespaceId { get; }
        public CardJson Data { get; }

        public LoadedCardJson(
            string sourceAssetPath,
            string category,
            string namespaceId,
            CardJson data)
        {
            SourceAssetPath = sourceAssetPath;
            Category = category;
            NamespaceId = namespaceId;
            Data = data;
        }
    }

    public sealed class LoadedCardPackJson
    {
        public string PackFolderAssetPath { get; }
        public string PackName { get; }
        public CardPackJson Metadata { get; }
        public List<LoadedCardJson> Cards { get; } = new();

        public LoadedCardPackJson(
            string packFolderAssetPath,
            string packName,
            CardPackJson metadata)
        {
            PackFolderAssetPath = packFolderAssetPath;
            PackName = packName;
            Metadata = metadata;
        }
    }
}
