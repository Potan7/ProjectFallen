using Cysharp.Threading.Tasks;
using Runtime.Game.Card;

namespace Runtime.Game.Network
{
    public interface INetworkGameStateBroadcaster
    {
        void SetLastDiceResult(int diceResult);
        void BroadcastDiceRoll(int playerId, int rawResult, int resolvedResult);
        UniTask PlayDicePresentationAsync(int result, int requiredClientCount);
        UniTask PlayDicePresentationAsync(int[] results, int requiredClientCount);
        UniTask AdjustDicePresentationAsync(int result, int requiredClientCount);
        void BroadcastCardUseStarted(
            int cardPlayId,
            int entryId,
            int playerId,
            ulong networkCardId,
            bool isAnnouncementConcealed,
            bool waitsForCounter,
            CardUseSelection selection,
            int rootEntryId,
            int rootPlayerId,
            ulong rootNetworkCardId,
            bool isRootAnnouncementConcealed,
            CardUseSelection rootSelection,
            bool rootIsTrapTrigger,
            float responseTimeoutSeconds);
        void BroadcastCardUseResolved(int cardPlayId);
        void BroadcastCardChainResolved(int cardPlayId, string summary, string result);
        void BroadcastActionCardLimitReached(bool reached);
        void BroadcastGameLog(string message);
        void BroadcastBoardSlotTriggered(int presentationId, int playerId, int tileIndex, string description);
        void BroadcastTrapPlacement(ArmedTrapInstance trap);
        void BroadcastTrapRemoval(ArmedTrapInstance trap);
        void BroadcastVictory(int winnerPlayerId);
    }
}
