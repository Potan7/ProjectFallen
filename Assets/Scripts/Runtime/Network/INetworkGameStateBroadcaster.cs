namespace Runtime.Network
{
    public interface INetworkGameStateBroadcaster
    {
        void SetCurrentTurnPlayer(int playerId);
        void SetLastDiceResult(int diceResult);
    }
}
