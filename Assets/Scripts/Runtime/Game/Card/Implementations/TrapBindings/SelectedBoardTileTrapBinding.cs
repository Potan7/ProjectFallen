

namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class SelectedBoardTileTrapBinding : TrapBindingDefinition
    {
        public override bool TryCreateBinding(
            in CardRuleContext context,
            int targetPlayerId,
            out TrapBinding binding)
        {
            int tileIndex = context.SelectedTileIndex;
            if (targetPlayerId < 0 || tileIndex < 0 || tileIndex >= context.Services.Board.TrackLength)
            {
                binding = default;
                return false;
            }

            binding = TrapBinding.ForBoardTile(targetPlayerId, tileIndex);
            return true;
        }
    }
}
