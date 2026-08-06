using System.Collections.Generic;
using UnityEngine;

namespace Runtime.Game.Card
{
    public class CardService : ICardService
    {
        private readonly ICardDatabase _cardDatabase;

        private readonly List<CardData> _poolDrawCache = new();

        public CardService(ICardDatabase cardDatabase)
        {
            _cardDatabase = cardDatabase;
        }

        public bool TryDrawCard(string poolId, out string namespaceId)
        {
            namespaceId = null;
            IReadOnlyList<CardData> cards = _cardDatabase.GetCardsByPool(poolId);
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
            IReadOnlyList<CardData> cards = _cardDatabase.GetCardsByPool(poolId);
            if (cards == null || cards.Count == 0 || count <= 0)
            {
                Debug.LogWarning($"DrawCard: 카드 풀이 비어 있습니다. Pool: {poolId}");
                return false;
            }

            _poolDrawCache.Clear();
            for (int i = 0; i < cards.Count; i++)
                _poolDrawCache.Add(cards[i]);

            int resultCount = Mathf.Min(count, _poolDrawCache.Count);
            for (int i = 0; i < resultCount; i++)
            {
                int selectedIndex = Random.Range(0, _poolDrawCache.Count);
                namespaceIds.Add(_poolDrawCache[selectedIndex].namespaceId);
                _poolDrawCache.RemoveAt(selectedIndex);
            }

            return namespaceIds.Count > 0;
        }
    }
}
