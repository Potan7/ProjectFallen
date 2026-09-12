using System;
using System.Collections.Generic;
using R3;
using Runtime.Game.Card;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class ClientPlayerHandStore : IDisposable
    {
        private readonly Dictionary<int, List<HandCard>> _handsByPlayerId = new();
        private readonly Subject<(int PlayerId, int TransferPlayerId)> _handChanged = new();

        public Observable<(int PlayerId, int TransferPlayerId)> HandChanged => _handChanged;

        public void UpdateHand(int playerId, List<HandCard> handCards, int transferPlayerId = -1)
        {
            if (!_handsByPlayerId.TryGetValue(
                    playerId,
                    out List<HandCard> storedHand))
            {
                storedHand = new List<HandCard>();
                _handsByPlayerId.Add(playerId, storedHand);
            }

            storedHand.Clear();
            storedHand.AddRange(handCards);
            _handChanged.OnNext((playerId, transferPlayerId));
        }

        public bool TryGetHand(int playerId, out IReadOnlyList<HandCard> hand)
        {
            if (_handsByPlayerId.TryGetValue(
                    playerId,
                    out List<HandCard> storedHand))
            {
                hand = storedHand;
                return true;
            }

            hand = Array.Empty<HandCard>();
            return false;
        }

        public void Dispose()
        {
            _handChanged.OnCompleted();
            _handChanged.Dispose();
            _handsByPlayerId.Clear();
        }
    }
}
