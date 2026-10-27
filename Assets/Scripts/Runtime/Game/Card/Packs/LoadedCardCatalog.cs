using System;
using System.Collections.Generic;
using Runtime.Shared;
using UnityEngine;

namespace Runtime.Game.Card.Packs
{
    public sealed class LoadedCardCatalog : IDisposable
    {
        public readonly List<CardData> Cards = new();
        public readonly List<CardPackManifestEntry> Packs = new();
        public CardCatalogHash Hash { get; internal set; }
        internal readonly List<UnityEngine.Object> Images = new();

        public void Dispose()
        {
            foreach (var image in Images)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(image);
                else UnityEngine.Object.DestroyImmediate(image);
            }
            Images.Clear();
            Cards.Clear();
        }
    }
}
