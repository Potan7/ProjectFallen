using System.Collections.Generic;

namespace Runtime.Card
{
    public class CardService : ICardService
    {
        private readonly ICardDatabase _cardDatabase;

        private readonly Dictionary<int, List<int>> _playerHands = new();
        
        
        
        public void DrawCard(int playerId, IEnumerable<CardType> allowedTypes, int count)
        {
            throw new System.NotImplementedException();
        }

        public void GenerateDraftOptions(IList<int> draftValue, IEnumerable<CardType> allowedTypes, int counts)
        {
            throw new System.NotImplementedException();
        }

        public void AddCard(int playerId, int cardId)
        {
            throw new System.NotImplementedException();
        }

        public bool ValidatePlayCard(int playerId, int cardId)
        {
            throw new System.NotImplementedException();
        }

        public void UseCard(int playerId, int cardId)
        {
            throw new System.NotImplementedException();
        }

        public bool StealCard(int stealerId, int victimId, out int stolenCardId)
        {
            throw new System.NotImplementedException();
        }

        public bool DiscardCard(int playerId, int cardId)
        {
            throw new System.NotImplementedException();
        }

        public IReadOnlyList<int> GetHand(int playerId)
        {
            throw new System.NotImplementedException();
        }
    }
}