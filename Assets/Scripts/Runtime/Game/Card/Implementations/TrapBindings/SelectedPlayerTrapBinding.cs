
namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class SelectedPlayerTrapBinding : TrapBindingDefinition
    {
        public override bool TryCreateBinding(
            in CardRuleContext context,
            int targetPlayerId,
            out TrapBinding binding)
        {
            if (targetPlayerId < 0 || !context.Services.Players.TryGet(targetPlayerId, out _))
            {
                binding = default;
                return false;
            }

            binding = TrapBinding.ForTargetPlayer(targetPlayerId);
            return true;
        }
    }

    [System.Serializable]
    public sealed class GlobalTrapBinding : TrapBindingDefinition
    {
        [UnityEngine.SerializeField]
        private bool includeOwner = true;

        public GlobalTrapBinding()
        {
        }

        public GlobalTrapBinding(bool includeOwner)
        {
            this.includeOwner = includeOwner;
        }

        public override bool TryCreateBinding(
            in CardRuleContext context,
            int targetPlayerId,
            out TrapBinding binding)
        {
            // 전역 함정은 선택 대상을 저장하지 않고 모든 플레이어 이벤트를 감시합니다.
            binding = TrapBinding.ForGlobal(includeOwner);
            return true;
        }
    }
}
