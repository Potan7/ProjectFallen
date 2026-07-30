using System.Collections.Generic;
using UnityEngine;

namespace Runtime.Game.Card
{
    /// <summary>
    /// 여러 카드 데이터를 하나의 시트 단위로 묶어 관리하는 ScriptableObject 에셋 템플릿입니다.
    /// </summary>
    [CreateAssetMenu(fileName = "CardDataSheet", menuName = "ScriptableObjects/CardDataSheet", order = 0)]
    public class CardDataSheet : ScriptableObject
    {
        public const string AddressableLabel = "CardDataSheet";

        [Header("Data Pack")]
        public string dataPackName;
        public int dataPackVersion = 1;

        [Header("Card Collection")]
        public List<CardData> cards = new();
    }
}
