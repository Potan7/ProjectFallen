using System.Collections.Generic;
using UnityEngine;
using Runtime.Shared;

namespace Runtime.Game.Card
{
    public class CardService : ICardService
    {
        private readonly ICardDatabase _cardDatabase;
        private readonly NetworkSession _session;

        private readonly List<CardData> _poolDrawCache = new();

        public CardService(ICardDatabase cardDatabase, NetworkSession session = null)
        {
            _cardDatabase = cardDatabase;
            _session = session;
        }

        public bool TryDrawCard(string poolId, out string namespaceId)
        {
            namespaceId = null;
            IReadOnlyList<CardData> cards = GetEnabledCards(poolId);
            if (cards == null || cards.Count == 0)
            {
                Debug.LogWarning($"DrawCard: 카드 풀이 비어 있습니다. Pool: {poolId}");
                return false;
            }

            namespaceId = cards[Random.Range(0, cards.Count)].namespaceId;
            return true;
        }

        public bool TryDrawCards(string poolId, int count, List<string> namespaceIds)
        {
            namespaceIds.Clear();
            IReadOnlyList<CardData> cards = GetEnabledCards(poolId);
            if (cards == null || cards.Count == 0 || count <= 0)
            {
                Debug.LogWarning($"DrawCard: 카드 풀이 비어 있습니다. Pool: {poolId}");
                return false;
            }

            int resultCount = Mathf.Min(count, _poolDrawCache.Count);
            for (int i = 0; i < resultCount; i++)
            {
                int selectedIndex = Random.Range(0, _poolDrawCache.Count);
                namespaceIds.Add(_poolDrawCache[selectedIndex].namespaceId);
                _poolDrawCache.RemoveAt(selectedIndex);
            }

            return namespaceIds.Count > 0;
        }

        private IReadOnlyList<CardData> GetEnabledCards(string poolId)
        {
            // 턴·타일·카드 효과의 추첨이 모두 같은 제외 규칙을 거칩니다.
            _poolDrawCache.Clear();
            var cards = _cardDatabase.GetCardsByPool(poolId);
            if (cards == null) return _poolDrawCache;
            RoomSettings rules = _session?.RoomSettings ?? RoomSettings.Default;
            foreach (var card in cards)
                if (rules.IsCardEnabled(card.namespaceId)) _poolDrawCache.Add(card);
            return _poolDrawCache;
        }
    }
}
