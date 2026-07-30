using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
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
        private AsyncOperationHandle<IList<CardCatalogManifest>> _loadHandle;

        public bool IsReady { get; private set; }
        public bool IsValid { get; private set; }
        public CardCatalogHash CatalogHash { get; private set; }

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            IsReady = false;
            IsValid = false;
            CatalogHash = default;

            _loadHandle = Addressables.LoadAssetsAsync<CardCatalogManifest>(
                CardCatalogManifest.AddressableLabel,
                null);
            try
            {
                await _loadHandle.WithCancellation(cancellation);
                IList<CardCatalogManifest> manifests = _loadHandle.Result;
                if (manifests == null ||
                    manifests.Count != 1 ||
                    manifests[0] == null ||
                    manifests[0].catalogHash.IsEmpty)
                {
                    Debug.LogError(
                        "[CardCatalogService] Exactly one valid card catalog manifest is required.");
                    return;
                }

                CatalogHash = manifests[0].catalogHash;
                IsValid = true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                IsReady = true;
            }
        }

        public void Dispose()
        {
            if (_loadHandle.IsValid())
                Addressables.Release(_loadHandle);

            IsReady = false;
            IsValid = false;
            CatalogHash = default;
        }
    }
}
