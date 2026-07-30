using System.Collections;
using System.Collections.Generic;

namespace Runtime.Game.Card
{
    public interface ICardService
    {
        bool TryDrawCard(CardType cardType, out string namespaceId);
        bool TryDrawCard(CardType[] targetCardTypes, out string namespaceId);
    }
}
