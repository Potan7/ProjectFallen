using UnityEngine;
using System;
using System.Collections.Generic;

namespace Runtime.Card
{
    public enum CardType
    {
        Normal,
        Trap,
        Counter,
        Wild,
    }

    public enum TargetType
    {
        Self,                   // 시전자 본인
        SelectedPlayer,         // 타겟 지정된 플레이어 (본인 포함)
        AllPlayers,             // 모두
        AllExceptSelf,          // 자신을 제외한 모두
        RandomPlayer,           // 무작위 1인
        LowestPositionPlayer,   // 꼴찌 플레이어
        HighestPositionPlayer   // 1등 플레이어
    }

    public enum ValueSourceType
    {
        Constant,               // 고정 상수 (constantValue 필드 사용)
        MyCurrentTileIndex,     // 내 현재 칸 번호
        TargetHandCardCount,    // 타겟의 패 장수
        LastDiceResult          // 직전 주사위 눈
    }

    public enum ActionType
    {
        Move,           // 이동
        DrawCard,       // 드로우
        DiscardCard,    // 디스카드
        StealCard,      // 훔치기
        SwapHand,       // 패 교환
        ApplyBuff,      // 상태 효과 부여 (버프/디버프)
        Counter,        // 무효화 (스택 내 다른 효과 취소)
        Redirect,       // 대상 변경
        Reflect         // 효과 반사
    }

    [Serializable]
    public class EffectUnit
    {
        public TargetType targetType;
        public ValueSourceType valueSource;
        public int constantValue;
        public ActionType actionType;
    }

    [Serializable]
    public class CardData
    {
        [Header("Card Data")]
        public int cardId;
        public string cardName;
        public Sprite cardImage;
        
        [TextArea(3, 10)]
        public string cardDescription;
        
        [Header("Card Settings")]
        public CardType cardType;
        
        [Header("Composite Effects")]
        public List<EffectUnit> effects = new();
    }
}