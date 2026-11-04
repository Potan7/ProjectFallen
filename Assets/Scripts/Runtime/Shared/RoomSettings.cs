using System;
using System.Collections.Generic;
using Runtime.Game.Card;

namespace Runtime.Shared
{
    public struct RoomSettings
    {
        public int CardResponseSeconds;
        public int TurnDraftCandidateCount;
        public int TurnDrawCount;
        public bool UseTurnDraft;
        public int MapLength;
        public int WildTileCount;
        public string[] DisabledPacks;
        public string[] DisabledCards;

        public static RoomSettings Default => new()
        {
            CardResponseSeconds = 30, TurnDraftCandidateCount = 3,
            TurnDrawCount = 1, UseTurnDraft = true, MapLength = 52, WildTileCount = 3,
            DisabledPacks = Array.Empty<string>(), DisabledCards = Array.Empty<string>()
        };

        public bool IsValid => CardResponseSeconds >= 5 && CardResponseSeconds <= 120 && CardResponseSeconds % 5 == 0 &&
            TurnDraftCandidateCount >= 2 && TurnDraftCandidateCount <= 5 && TurnDrawCount >= 0 && TurnDrawCount <= 5 &&
            MapLength >= 16 && MapLength <= 160 && MapLength % 4 == 0 &&
            WildTileCount >= 0 && WildTileCount <= 12 && WildTileCount <= MapLength - 2;

        public static string PackOf(string cardId)
        {
            int separator = cardId?.IndexOf(':') ?? -1;
            return separator > 0 ? cardId.Substring(0, separator) : "";
        }

        public bool IsCardEnabled(string cardId) => !string.IsNullOrEmpty(cardId) &&
            Array.IndexOf(DisabledPacks ?? Array.Empty<string>(), PackOf(cardId)) < 0 &&
            Array.IndexOf(DisabledCards ?? Array.Empty<string>(), cardId) < 0;

        public RoomSettings Copy()
        {
            // 설정창의 편집 목록이 서버에서 확정한 배열을 바꾸지 않도록 분리합니다.
            var copy = this;
            copy.DisabledPacks = (string[])(DisabledPacks?.Clone() ?? Array.Empty<string>());
            copy.DisabledCards = (string[])(DisabledCards?.Clone() ?? Array.Empty<string>());
            return copy;
        }

        public bool ValidateCatalog(IReadOnlyList<CardData> cards, out string error)
        {
            error = null;
            if (!IsValid) { error = "설정값의 허용 범위를 확인해 주세요."; return false; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var packs = new HashSet<string>(StringComparer.Ordinal);
            int turn = 0, effect = 0, wild = 0;
            foreach (var card in cards)
            {
                ids.Add(card.namespaceId);
                packs.Add(PackOf(card.namespaceId));
                if (!IsCardEnabled(card.namespaceId)) continue;
                if (card.pools.Contains(CardPoolIds.TurnDraft) && card.namespaceId != "core:this_game_is_boring" && card.namespaceId != "core:how_we_work") turn++;
                if (card.pools.Contains(CardPoolIds.EffectDraw)) effect++;
                if (card.pools.Contains(CardPoolIds.WildOnly)) wild++;
            }
            foreach (string pack in DisabledPacks ?? Array.Empty<string>())
                if (!packs.Contains(pack)) { error = "설치되지 않은 카드팩이 설정에 포함되어 있습니다."; return false; }
            foreach (string id in DisabledCards ?? Array.Empty<string>())
                if (!ids.Contains(id)) { error = "알 수 없는 카드가 제외 목록에 포함되어 있습니다."; return false; }
            if (effect == 0) error = "타일·효과 드로우에 사용할 카드를 최소 1종 허용해 주세요.";
            else if (TurnDrawCount > 0 && turn == 0) error = "턴 드로우에 사용할 일반 카드를 최소 1종 허용해 주세요.";
            else if (WildTileCount > 0 && wild == 0) error = "와일드 카드를 허용하거나 와일드 타일 수를 0으로 설정해 주세요.";
            return error == null;
        }
    }
}
