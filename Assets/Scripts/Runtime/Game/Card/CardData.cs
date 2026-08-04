using UnityEngine;
using System;
using System.Collections.Generic;

namespace Runtime.Game.Card
{
    public enum CardType
    {
        Normal,
        Trap,
        Counter,
        Wild,
    }

    [Serializable]
    public class CardData
    {
        [Header("Card Data")]
        public string namespaceId;
        public string category;
        public string cardName;
        public Sprite cardImage;
        
        [TextArea(3, 10)]
        public string cardDescription;
        
        [Header("Card Settings")]
        public CardType cardType;
        public bool skipCounterResponse;
        
        [Header("Use Rule")]
        [SerializeReference]
        public List<CardCondition> useConditions = new();

        [SerializeReference]
        public CardTargetSelector targetSelector = new SelfTargetSelector();

        [SerializeReference]
        public List<CardEffect> useEffects = new();

        [Header("Trap Rule")]
        public TrapDefinition trapDefinition = new();
    }
}
