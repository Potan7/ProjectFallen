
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

            binding = TrapBinding.ForPlayer(targetPlayerId);
            return true;
        }
    }
}
