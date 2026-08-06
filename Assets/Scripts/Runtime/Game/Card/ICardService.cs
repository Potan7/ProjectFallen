using System.Collections.Generic;

namespace Runtime.Game.Card
{
    public interface ICardService
    {
        bool TryDrawCard(string poolId, out string namespaceId);
        bool TryDrawCards(string poolId, int count, List<string> namespaceIds);
    }
}
