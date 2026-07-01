using R3;

namespace ProjectFallen.Runtime.UI.GamePlay
{
    // UI가 관찰할 데이터
    public class GameUIState
    {
        public readonly ReactiveProperty<int> CurrentTurnPlayerId = new ReactiveProperty<int>(-1);
        public readonly ReactiveProperty<int> LastDiceResult = new ReactiveProperty<int>(-1);
    }
}