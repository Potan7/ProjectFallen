using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using VContainer.Unity;

namespace Runtime.Game.Card
{
    public interface ICardDatabase
    {
        bool IsCatalogValid { get; }
        CardData GetCardData(string namespaceId);
        bool TryGetCardData(string namespaceId, out CardData cardData);
        bool TryGetNamespaceId(ulong networkCardId, out string namespaceId);
        bool TryGetNetworkCardId(string namespaceId, out ulong networkCardId);
        IReadOnlyList<CardData> GetCardAllCardsByType(CardType cardType);
        IReadOnlyList<CardData> GetCardsByPool(string poolId);
    }
    
    public class CardDatabase : ICardDatabase, IAsyncStartable, IDisposable
    {
        private readonly Dictionary<string, CardData> _cardDataDict =
            new(StringComparer.Ordinal);
        private readonly Dictionary<ulong, string> _namespaceIdByNetworkId = new();
        private readonly Dictionary<CardType, List<CardData>> _cardTypeDict = new();
        private readonly Dictionary<string, List<CardData>> _cardsByPool =
            new(StringComparer.Ordinal);
        private AsyncOperationHandle<IList<CardDataSheet>> _loadHandle;

        public bool IsCatalogValid { get; private set; }

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            _cardDataDict.Clear();
            _namespaceIdByNetworkId.Clear();
            _cardTypeDict.Clear();
            _cardsByPool.Clear();
            IsCatalogValid = true;

            // 동일한 라벨("CardDataSheet")로 지정된 모든 CardDataSheet 에셋들을 로드합니다.
            _loadHandle = Addressables.LoadAssetsAsync<CardDataSheet>(
                CardDataSheet.AddressableLabel,
                null);
            try
            {
                Debug.Log($"[CardDatabase] {CardDataSheet.AddressableLabel} Load Begin.");
                await _loadHandle.WithCancellation(cancellation);
                var sheets = _loadHandle.Result;
                if (sheets == null || sheets.Count == 0)
                {
                    Debug.LogError(
                        "[CardDatabase] No CardDataSheet assets were loaded.");
                    IsCatalogValid = false;
                    return;
                }

                var cardSources = new Dictionary<string, string>(StringComparer.Ordinal);

                foreach (var sheet in sheets)
                {
                    if (sheet == null || sheet.cards == null) continue;

                    for (int cardIndex = 0; cardIndex < sheet.cards.Count; cardIndex++)
                    {
                        CardData card = sheet.cards[cardIndex];
                        if (card == null)
                            continue;

                        string currentSource =
                            $"{sheet.name}[{cardIndex}] '{card.cardName}'";
                        if (string.IsNullOrWhiteSpace(card.namespaceId))
                        {
                            Debug.LogError(
                                $"[CardDatabase] Empty Namespace ID at {currentSource}.");
                            IsCatalogValid = false;
                            continue;
                        }

                        if (_cardDataDict.ContainsKey(card.namespaceId))
                        {
                            cardSources.TryGetValue(card.namespaceId, out string existingSource);
                            Debug.LogError(
                                $"[CardDatabase] Duplicate card ID {card.namespaceId}. " +
                                $"Keeping {existingSource}, ignoring {currentSource}.");
                            IsCatalogValid = false;
                            continue;
                        }

                        _cardDataDict.Add(card.namespaceId, card);
                        cardSources.Add(card.namespaceId, currentSource);

                        ulong networkId =
                            CardNetworkIdUtility.Create(card.namespaceId).Value;
                        if (_namespaceIdByNetworkId.TryGetValue(
                                networkId,
                                out string conflictingNamespaceId) &&
                            !string.Equals(
                                conflictingNamespaceId,
                                card.namespaceId,
                                StringComparison.Ordinal))
                        {
                            Debug.LogWarning(
                                $"[CardDatabase] Network card hash collision {networkId:X16}: " +
                                $"{conflictingNamespaceId} <-> {card.namespaceId}.");
                            IsCatalogValid = false;
                        }
                        else
                        {
                            _namespaceIdByNetworkId[networkId] = card.namespaceId;
                        }

                        if (!_cardTypeDict.ContainsKey(card.cardType))
                        {
                            _cardTypeDict.Add(card.cardType, new List<CardData>());
                        }
                        _cardTypeDict[card.cardType].Add(card);

                        if (card.pools == null)
                            continue;

                        for (int poolIndex = 0; poolIndex < card.pools.Count; poolIndex++)
                        {
                            string poolId = card.pools[poolIndex];
                            if (string.IsNullOrWhiteSpace(poolId))
                                continue;

                            if (!_cardsByPool.TryGetValue(poolId, out List<CardData> pool))
                            {
                                pool = new List<CardData>();
                                _cardsByPool.Add(poolId, pool);
                            }

                            pool.Add(card);
                        }
                    }
                }

                Debug.Log($"[CardDatabase] Loaded and merged <color=yellow>{_cardDataDict.Count} cards</color> from <color=yellow>{sheets.Count} sheets</color>.");
            }
            catch (Exception e)
            {
                IsCatalogValid = false;
                Debug.LogException(e);
            }
        }
        
        public CardData GetCardData(string namespaceId) =>
            namespaceId != null
                ? _cardDataDict.GetValueOrDefault(namespaceId)
                : null;

        public bool TryGetCardData(string namespaceId, out CardData cardData)
        {
            cardData = null;
            return namespaceId != null &&
                   _cardDataDict.TryGetValue(namespaceId, out cardData);
        }

        public bool TryGetNamespaceId(ulong networkCardId, out string namespaceId)
        {
            return _namespaceIdByNetworkId.TryGetValue(networkCardId, out namespaceId);
        }

        public bool TryGetNetworkCardId(string namespaceId, out ulong networkCardId)
        {
            networkCardId = default;
            if (string.IsNullOrWhiteSpace(namespaceId) ||
                !_cardDataDict.ContainsKey(namespaceId))
                return false;

            networkCardId = CardNetworkIdUtility.Create(namespaceId).Value;
            return _namespaceIdByNetworkId.TryGetValue(
                       networkCardId,
                       out string resolvedNamespaceId) &&
                   string.Equals(
                       resolvedNamespaceId,
                       namespaceId,
                       StringComparison.Ordinal);
        }

        public IReadOnlyList<CardData> GetCardAllCardsByType(CardType cardType)
        {
            return _cardTypeDict.GetValueOrDefault(cardType);
        }

        public IReadOnlyList<CardData> GetCardsByPool(string poolId)
        {
            return poolId != null
                ? _cardsByPool.GetValueOrDefault(poolId)
                : null;
        }

        public void Dispose()
        {
            if (_loadHandle.IsValid())
            {
                Addressables.Release(_loadHandle);
            }
            _cardDataDict.Clear();
            _namespaceIdByNetworkId.Clear();
            _cardTypeDict.Clear();
            _cardsByPool.Clear();
            IsCatalogValid = false;
        }
    }
}
