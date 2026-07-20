
namespace Runtime.Game.Card
{
    [System.Serializable]
    public sealed class PlayerLandedOnBoundTileCondition : TrapTriggerCondition
    {
        public override bool IsSatisfied(ArmedTrapInstance trap, TrapTriggerPayload payload)
        {
            return payload is PlayerLandedTriggerPayload landed &&
                   trap.Binding.Kind == TrapBindingKind.BoardTile &&
                   trap.Binding.PlayerId == landed.SubjectPlayerId &&
                   trap.Binding.TileIndex == landed.TileIndex;
        }
    }
}
