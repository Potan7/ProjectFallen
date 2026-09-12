using System;
using System.Collections.Generic;
using R3;
using Runtime.Game.Card;
using Runtime.Game.UI.GamePlay;

// Run: dotnet run --project Tests/HandUpdates
using var store = new ClientPlayerHandStore();
var updates = new List<(int Player, int Other, int Count)>();
using var subscription = store.HandChanged.Subscribe(change =>
{
    if (!store.TryGetHand(change.PlayerId, out var hand))
        throw new Exception("Hand must be stored before publishing the change.");
    updates.Add((change.PlayerId, change.TransferPlayerId, hand.Count));
});

var source = new List<HandCard> { new(1, "test:a"), new(2, "test:b") };
store.UpdateHand(0, source);
source.RemoveAt(0);
store.UpdateHand(0, source, transferPlayerId: 1);
store.UpdateHand(1, new List<HandCard> { new(1, "test:a") }, transferPlayerId: 0);
source.Clear();
store.UpdateHand(0, source);
store.UpdateHand(1, new List<HandCard> { new(1, "test:a"), new(2, "test:c") });

var expected = new[] { (0, -1, 2), (0, 1, 1), (1, 0, 1), (0, -1, 0), (1, -1, 2) };
if (updates.Count != expected.Length)
    throw new Exception("Missing or duplicate hand notification.");
for (int i = 0; i < expected.Length; i++)
    if (updates[i] != expected[i])
        throw new Exception($"Incorrect transfer routing at update {i}: {updates[i]}");
if (!store.TryGetHand(1, out var recipient) || recipient[0].NamespaceId != "test:a")
    throw new Exception("Updating another player's hand corrupted the recipient's cards.");
Console.WriteLine("PASS: transfer directions, discard/draw metadata reset, and player hand isolation.");
