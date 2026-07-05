using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using VContainer.Unity;

namespace Runtime.Card
{
    public interface ICardDatabase
    {
        CardData GetCardData(int cardId);
        bool TryGetCardData(int cardId, out CardData cardData);
        IReadOnlyList<CardData> GetCardAllCardsByType(CardType cardType);
    }
    
    public class CardDatabase : ICardDatabase, IAsyncStartable, IDisposable
    {
        private const string CardDataSheetLabel = "CardDataSheet";
        private readonly Dictionary<int, CardData> _cardDataDict = new();
        private readonly Dictionary<CardType, List<CardData>> _cardTypeDict = new();
        private AsyncOperationHandle<IList<CardDataSheet>> _loadHandle;

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            // 동일한 라벨("CardDataSheet")로 지정된 모든 CardDataSheet 에셋들을 로드합니다.
            _loadHandle = Addressables.LoadAssetsAsync<CardDataSheet>(CardDataSheetLabel, null);
            try
            {
                Debug.Log($"[CardDatabase] {CardDataSheetLabel} Load Begin.");
                await _loadHandle.WithCancellation(cancellation);
                var sheets = _loadHandle.Result;
                
                foreach (var sheet in sheets)
                {
                    if (sheet == null || sheet.cards == null) continue;
                    
                    foreach (var card in sheet.cards)
                    {
                        _cardDataDict.Add(card.cardId, card);
                        if (!_cardTypeDict.ContainsKey(card.cardType))
                        {
                            _cardTypeDict.Add(card.cardType, new List<CardData>());
                        }
                        _cardTypeDict[card.cardType].Add(card);
                    }
                }

                Debug.Log($"[CardDatabase] Loaded and merged <color=yellow>{_cardDataDict.Count} cards</color> from <color=yellow>{sheets.Count} sheets</color>.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
        
        public CardData GetCardData(int cardId) => _cardDataDict.GetValueOrDefault(cardId);
        public bool  TryGetCardData(int cardId, out CardData cardData) => _cardDataDict.TryGetValue(cardId, out cardData);

        public IReadOnlyList<CardData> GetCardAllCardsByType(CardType cardType)
        {
            return _cardTypeDict.GetValueOrDefault(cardType);
        }

        public void Dispose()
        {
            if (_loadHandle.IsValid())
            {
                Addressables.Release(_loadHandle);
            }
            _cardDataDict.Clear();
        }
    }
}