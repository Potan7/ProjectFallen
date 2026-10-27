using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Runtime.Game.Card;
using Runtime.Game.Card.Packs;
using Runtime.Shared;
using UnityEngine;

public static class JsonCardPacks
{
    public static string Run()
    {
        string tempBase = Path.GetFullPath("Temp");
        string root = Path.Combine(tempBase, "JsonCardPacks-" + Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(root, "extra");
        string file = Path.Combine(pack, "cards/normal/step.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        Texture2D texture = null;
        try
        {
            using var baseline = CardPackLoader.Load(new[] { CardPackLoader.BuiltInFolder });
            var old = UnityEditor.AssetDatabase.LoadAssetAtPath<CardDataSheet>("Assets/Generated/CardData/core.asset");
            Check(baseline.Cards.Count == old.cards.Count, "Core JSON card count changed.");
            foreach (var expected in old.cards)
            {
                var actual = baseline.Cards.Single(c => c.namespaceId == expected.namespaceId);
                Check(actual.cardType == expected.cardType && actual.cardName == expected.cardName && actual.pools.SequenceEqual(expected.pools), "Core metadata changed: " + actual.namespaceId);
                Check(actual.targetSelector.GetType() == expected.targetSelector.GetType(), "Core target changed.");
                Check(actual.useEffects.Count == expected.useEffects.Count, "Core effects changed.");
                for (int i = 0; i < actual.useEffects.Count; i++)
                    Check(actual.useEffects[i].GetType() == expected.useEffects[i].GetType() && JsonUtility.ToJson(actual.useEffects[i]) == JsonUtility.ToJson(expected.useEffects[i]), "Core effect parameters changed: " + actual.namespaceId);
                if (actual.cardType == CardType.Trap && actual.trapDefinition.triggerCondition != null)
                    Check(JsonUtility.ToJson(actual.trapDefinition.triggerCondition) == JsonUtility.ToJson(expected.trapDefinition.triggerCondition), "Core trap trigger changed.");
            }

            File.WriteAllText(Path.Combine(pack, "pack.json"), "{\"schemaVersion\":1,\"displayName\":\"Test\",\"version\":1}");
            var data = JObject.Parse(@"{
                'name':'Three steps', 'description':'Forward three', 'logDescription':'Forward three',
                'type':'Normal', 'pools':['effect_draw'], 'image':'images/card.png',
                'target':{'kind':'self'},
                'effects':[{'kind':'move','amount':3,'movementType':'WalkAndJump','triggerTileAction':true}]
            }");
            Directory.CreateDirectory(Path.Combine(pack, "images"));
            texture = new Texture2D(2, 2);
            texture.SetPixel(0, 0, Color.red);
            texture.Apply();
            string image = Path.Combine(pack, "images/card.png");
            File.WriteAllBytes(image, texture.EncodeToPNG());
            Write();
            using var combined = CardPackLoader.Load(new[] { CardPackLoader.BuiltInFolder, root });
            var step = combined.Cards.Single(c => c.namespaceId == "extra:step");
            Check(combined.Cards.Count == baseline.Cards.Count + 1 && step.cardImage.rect.width == 2, "External pack or PNG was not loaded.");
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Check((int)typeof(MoveCardEffect).GetField("moveCount", flags).GetValue(step.useEffects[0]) == 3 &&
                (bool)typeof(MoveCardEffect).GetField("triggerLandingSlot", flags).GetValue(step.useEffects[0]), "Move parameters were not applied.");
            using (var reversed = CardPackLoader.Load(new[] { root, CardPackLoader.BuiltInFolder }))
                Check(reversed.Hash.Equals(combined.Hash), "Hash depends on scan order.");
            File.WriteAllText(file, data.ToString(Newtonsoft.Json.Formatting.None));
            using (var compact = CardPackLoader.Load(new[] { CardPackLoader.BuiltInFolder, root }))
                Check(compact.Hash.Equals(combined.Hash), "Whitespace changed content hash.");
            data["effects"][0]["amount"] = 4;
            Write();
            using (var changed = CardPackLoader.Load(new[] { CardPackLoader.BuiltInFolder, root }))
                Check(!changed.Hash.Equals(combined.Hash), "Changed rule kept old hash.");
            Check((int)typeof(MoveCardEffect).GetField("moveCount", flags).GetValue(step.useEffects[0]) == 3, "An existing snapshot changed with disk contents.");
            data["effects"][0]["amount"] = 3;
            Write();
            texture.SetPixel(0, 0, Color.blue);
            texture.Apply();
            File.WriteAllBytes(image, texture.EncodeToPNG());
            using (var changed = CardPackLoader.Load(new[] { CardPackLoader.BuiltInFolder, root }))
                Check(!changed.Hash.Equals(combined.Hash), "Changed image kept old hash.");

            Reject(() => CardPackLoader.Load(new[] { root, root }), "duplicate pack");
            data["image"] = "../outside.png";
            Write();
            Reject(() => CardPackLoader.Load(new[] { root }), "escaping image path");
            data["image"] = "images/card.png";
            data["unknownField"] = true;
            Write();
            Reject(() => CardPackLoader.Load(new[] { root }), "unknown field");
            data.Remove("unknownField");
            data["effects"][0]["kind"] = "unknownEffect";
            Write();
            Reject(() => CardPackLoader.Load(new[] { root }), "unknown effect");
            data["effects"] = JArray.Parse("[{'kind':'drawCard','drawPool':'missing'}]");
            Write();
            Reject(() => CardPackLoader.Load(new[] { root }), "missing draw pool");
            data["effects"] = JArray.Parse("[{'kind':'drawCard','drawPool':'effect_draw','useDraft':true,'draftCandidateCount':3}]");
            Write();
            Reject(() => CardPackLoader.Load(new[] { root }), "insufficient draft candidates");
            File.WriteAllText(image, "invalid PNG");
            data["effects"] = JArray.Parse("[{'kind':'move','amount':3,'movementType':'WalkAndJump'}]");
            Write();
            Reject(() => CardPackLoader.Load(new[] { root }), "invalid PNG");

            using var service = new CardCatalogService();
            service.StartAsync().GetAwaiter().GetResult();
            Check(service.IsReady && service.IsValid, "Root catalog failed.");
            using var database = new CardDatabase(service);
            database.StartAsync().GetAwaiter().GetResult();
            Check(database.IsCatalogValid && database.GetCardData("core:draw_card") != null, "Game database did not use JSON snapshot.");
            foreach (var card in service.Cards)
                Check(database.TryGetNetworkCardId(card.namespaceId, out ulong id) && database.TryGetNamespaceId(id, out string resolved) && resolved == card.namespaceId, "Network ID mapping changed.");
            return $"PASS: {baseline.Cards.Count} core cards match previous effects; external JSON/PNG, deterministic hashes, immutable snapshot, invalid data rejection, shared catalog and game DB network IDs.";

            void Write() => File.WriteAllText(file, data.ToString());
        }
        finally
        {
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            if (Path.GetFullPath(root).StartsWith(tempBase + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) Directory.Delete(root, true);
        }
    }
    private static void Reject(Func<LoadedCardCatalog> load, string reason)
    {
        try { using var unexpected = load(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Accepted " + reason);
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
