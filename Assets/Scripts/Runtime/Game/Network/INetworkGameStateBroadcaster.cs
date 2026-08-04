using Runtime.Game.Card;

namespace Runtime.Game.Network
{
    public interface INetworkGameStateBroadcaster
    {
        void SetLastDiceResult(int diceResult);
        void BroadcastCardUseStarted(
            int cardPlayId,
            int playerId,
            ulong networkCardId,
            bool waitsForCounter,
            CardUseSelection selection);
        void BroadcastCounterCardUsed(
            int cardPlayId,
            int playerId,
            ulong networkCardId);
        void BroadcastCardUseResolved(int cardPlayId);
        void BroadcastTrapPlacement(ArmedTrapInstance trap);
        void BroadcastTrapRemoval(ArmedTrapInstance trap);
        void BroadcastVictory(int winnerPlayerId);
    }
}
