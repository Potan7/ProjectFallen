using Runtime.Game.Card;
using Runtime.Game.Card.Packs;
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

namespace Runtime.Shared
{
    [Serializable]
    public struct CardCatalogHash : IEquatable<CardCatalogHash>
    {
        public ulong Part0;
        public ulong Part1;
        public ulong Part2;
        public ulong Part3;

        public bool IsEmpty =>
            Part0 == 0 &&
            Part1 == 0 &&
            Part2 == 0 &&
            Part3 == 0;

        public bool Equals(CardCatalogHash other)
        {
            return Part0 == other.Part0 &&
                   Part1 == other.Part1 &&
                   Part2 == other.Part2 &&
                   Part3 == other.Part3;
        }

        public override bool Equals(object obj) =>
            obj is CardCatalogHash other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(Part0, Part1, Part2, Part3);

        public override string ToString() =>
            $"{Part0:X16}{Part1:X16}{Part2:X16}{Part3:X16}";
    }

    [Serializable]
    public struct CardPackManifestEntry
    {
        public string DataPackName;
        public int Version;
        public string ContentHash;
    }

    [CreateAssetMenu(
        fileName = "CardCatalogManifest",
        menuName = "ScriptableObjects/Card Catalog Manifest")]
    public sealed class CardCatalogManifest : ScriptableObject
    {
        public const string AddressableLabel = "CardCatalogManifest";

        public int schemaVersion = 1;
        public int cardCount;
        public CardCatalogHash catalogHash;
        public List<CardPackManifestEntry> dataPacks = new();
    }

    public sealed class CardCatalogService : IAsyncStartable, IDisposable
    {
        private LoadedCardCatalog _catalog;
        public bool IsReady { get; private set; }
        public bool IsValid { get; private set; }
        public CardCatalogHash CatalogHash => _catalog?.Hash ?? default;
        public IReadOnlyList<CardData> Cards => _catalog == null ? Array.Empty<CardData>() : _catalog.Cards;
        public IReadOnlyList<CardPackManifestEntry> Packs => _catalog == null ? Array.Empty<CardPackManifestEntry>() : _catalog.Packs;
        public string Error { get; private set; }

        public UniTask StartAsync(CancellationToken cancellation = default)
        {
            cancellation.ThrowIfCancellationRequested();
            IsReady = false;
            IsValid = false;
            Error = null;
            try
            {
                // Keep one snapshot for lobby validation, encyclopedia and game rules.
                _catalog = CardPackLoader.Load(CardPackLoader.DefaultFolders);
                IsValid = true;
                Debug.Log($"[CardCatalog] Loaded {_catalog.Cards.Count} cards from {_catalog.Packs.Count} JSON packs.");
            }
            catch (Exception exception)
            {
                Error = exception.Message;
                Debug.LogError("[CardCatalog] " + Error);
            }
            finally { IsReady = true; }
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _catalog?.Dispose();
            _catalog = null;
            IsReady = false;
            IsValid = false;
        }
    }
}
