using Runtime.Game.Card;

namespace Runtime.Game.Network
{
    public interface INetworkGameStateBroadcaster
    {
        void SetLastDiceResult(int diceResult);
        void BroadcastTrapPlacement(ArmedTrapInstance trap);
        void BroadcastTrapRemoval(ArmedTrapInstance trap);
        void BroadcastVictory(int winnerPlayerId);
    }
}
