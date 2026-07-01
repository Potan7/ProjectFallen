using R3;
using ObservableCollections;

namespace Runtime.UI.GamePlay
{
    // UI가 관찰할 데이터
    public class GameUIState
    {
        // 현재 턴인 플레이어
        public readonly ReactiveProperty<int> CurrentTurnPlayerId = new ReactiveProperty<int>(-1);
        // 마지막 주사위 롤 결과 
        public readonly ReactiveProperty<int> LastDiceResult = new ReactiveProperty<int>(-1);

        public ObservableDictionary<int, int> PlayerPositions = new ObservableDictionary<int, int>();
    }
}