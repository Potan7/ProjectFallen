using System.Collections.Generic;
using R3;
using ObservableCollections;
using Runtime.Game.Card;
using UnityEngine;

namespace Runtime.Game.UI.GamePlay
{
    // UI가 관찰할 데이터
    public class GameUIState
    {
        // 현재 턴인 플레이어
        public readonly ReactiveProperty<int> CurrentTurnPlayerId = new(-1);
        
        public readonly ReactiveProperty<Transform> CameraTargetTransform = new(null);
        
        // 마지막 주사위 롤 결과 
        public readonly ReactiveProperty<int> LastDiceResult = new(-1);

        public readonly ObservableDictionary<int, int> PlayerPositions = new();

        // 네트워크 매니저로부터 클라이언트 RPC를 받아 연출 뷰들에게 전달하는 반응형 서브젝트
        public readonly Subject<Game.Serialization.PlayerMovementData> OnPlayMovementPresentation = new();
        
        // 플레이어의 핸드
        public readonly ReactiveProperty<List<HandCard>> LocalPlayerHand = new();
    }
}
