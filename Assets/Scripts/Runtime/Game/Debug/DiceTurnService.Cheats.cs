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
                movementBroadcaster,
                advanceTurn: true);
        }

        public UniTask HandleScenarioRollDiceAsync(
            int playerId,
            int forcedDiceResult,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (!_diceService.ValidateRoll(forcedDiceResult))
                return UniTask.CompletedTask;

            // 시나리오의 다음 액션이 턴 전환을 명시적으로 결정합니다.
            return ResolveRollAsync(
                playerId,
                forcedDiceResult,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster,
                advanceTurn: false,
                triggerBoardSlot: false);
        }
    }
}
#endif
