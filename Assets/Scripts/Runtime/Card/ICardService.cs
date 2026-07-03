using System.Collections;
using System.Collections.Generic;

namespace Runtime.Card
{
    public interface ICardService
    {
        // 카드 한 장 드로우하기
        int DrawCard(CardType cardType);
        int DrawCard(CardType[] targetCardTypes);

    }
}