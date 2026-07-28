#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Cysharp.Threading.Tasks;
using Runtime.Game.Network;

namespace Runtime.Game.GameFlow
{
    public sealed partial class DiceTurnService
    {
        public async UniTask HandleForcedRollDiceAsync(
            int playerId,
            int forcedDiceResult,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_diceService.ValidateRoll(forcedDiceResult))
                return;

            await ResolveRollAsync(
                playerId,
                forcedDiceResult,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
        }
    }
}
#endif
