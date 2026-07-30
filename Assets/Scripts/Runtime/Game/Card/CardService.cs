using System.Collections.Generic;
using UnityEngine;

namespace Runtime.Game.Card
{
    public class CardService : ICardService
    {
        private readonly ICardDatabase _cardDatabase;

        private List<IReadOnlyList<CardData>> _cardCache = new();

        public CardService(ICardDatabase cardDatabase)
        {
            _cardDatabase = cardDatabase;
        }

        public bool TryDrawCard(CardType cardType, out string namespaceId)
        {
            namespaceId = null;
            var list = _cardDatabase.GetCardAllCardsByType(cardType);
            if (list == null || list.Count == 0)
            {
                Debug.LogWarning($"DrawCard: 조건에 맞는 카드가 없습니다. CardType: {cardType}");
                return false;
            }

            int idx = Random.Range(0, list.Count);
            namespaceId = list[idx].namespaceId;
            return true;
        }

        public bool TryDrawCard(CardType[] targetCardTypes, out string namespaceId)
        {
            namespaceId = null;
            _cardCache.Clear();
            int allCount = 0;

            // 타겟 카드 리스트 수집 및 전체 개수 캐싱
            foreach (var type in targetCardTypes)
            {
                var list = _cardDatabase.GetCardAllCardsByType(type);
                if (list == null || list.Count == 0)
                    continue;

                allCount += list.Count;
                _cardCache.Add(list);
            }

            // 뽑을 카드가 아예 없는 경우 방어 코드
            if (allCount == 0)
            {
                Debug.LogWarning("DrawCard: 조건에 맞는 카드가 하나도 없습니다.");
                return false;
            }

            // 0 ~ (allCount - 1) 사이의 랜덤 인덱스 추출
            int cardIdx = Random.Range(0, allCount);

            // 리스트를 순회하며 당첨 카드 찾기
            foreach (var list in _cardCache)
            {
                // 남은 랜덤 인덱스가 현재 리스트의 크기보다 작다면, 
                // 당첨 카드가 이 리스트 안에 있다는 뜻입니다.
                if (cardIdx < list.Count)
                {
                    namespaceId = list[cardIdx].namespaceId;
                    return true;
                }
        
                // 이 리스트에 없다면, 현재 리스트의 크기만큼 인덱스를 차감하고 다음 리스트로 넘어갑니다.
                cardIdx -= list.Count;
            }

            return false;
        }
    }
}
