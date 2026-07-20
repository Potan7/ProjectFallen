namespace Runtime.Game.Network
{
    /// <summary>
    /// 네트워크 멀티플레이어 게임의 흐름 및 RPC 요청을 중재하는 NetworkGameManager의 추상 인터페이스입니다.
    /// </summary>
    public interface INetworkGameManager
    {
        bool IsServer { get; }
        bool IsClient { get; }
        void RequestRollDiceFromLocalPlayer();
        void CmdRequestRollDice(int playerId);
    }
}
