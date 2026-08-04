using R3;
using ObservableCollections;
using Runtime.Game.Card;
using UnityEngine;

namespace Runtime.Game.UI.GamePlay
{
    public readonly struct CardUseAnnouncement
    {
        public readonly int CardPlayId;
        public readonly int PlayerId;
        public readonly string NamespaceId;
        public readonly bool WaitsForCounter;
        public readonly CardUseSelection Selection;
        public readonly bool CanLocalRespond;

        public CardUseAnnouncement(
            int cardPlayId,
            int playerId,
            string namespaceId,
            bool waitsForCounter,
            CardUseSelection selection,
            bool canLocalRespond)
        {
            CardPlayId = cardPlayId;
            PlayerId = playerId;
            NamespaceId = namespaceId;
            WaitsForCounter = waitsForCounter;
            Selection = selection;
            CanLocalRespond = canLocalRespond;
        }
    }

    // UI가 관찰할 데이터
    public class GameUIState
    {
        // 현재 턴인 플레이어
        public readonly ReactiveProperty<int> CurrentTurnPlayerId = new(-1);
        
        public readonly ReactiveProperty<Transform> CameraTargetTransform = new(null);
        
        // 마지막 주사위 롤 결과 
        public readonly ReactiveProperty<int> LastDiceResult = new(-1);

        public readonly ReactiveProperty<int> WinnerPlayerId = new(-1);

        public readonly ObservableDictionary<int, int> PlayerPositions = new();

        // 현재 대응 창을 카드 클릭 처리에서도 동일하게 참조합니다.
        public CardUseAnnouncement? PendingCardUse { get; set; }

        // 네트워크 매니저로부터 클라이언트 RPC를 받아 연출 뷰들에게 전달하는 반응형 서브젝트
        public readonly Subject<Game.Serialization.PlayerMovementData> OnPlayMovementPresentation = new();
        public readonly Subject<CardUseAnnouncement> OnCardUseAnnounced = new();
        public readonly Subject<int> OnCardUseResolved = new();
        
    }
}
