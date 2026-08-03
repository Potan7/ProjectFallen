using System.Collections.Generic;
using R3;

namespace Runtime.Game.GameFlow
{
    /// <summary>
    /// 게임 전반의 비즈니스 턴 흐름(순서 제어 및 소유권 유효성 판단)을 담당하는 서비스 인터페이스.
    /// </summary>
    public interface IGameFlowService
    {
        /// <summary>
        /// 현재 턴을 소유하고 있는 플레이어의 고유 ID를 반환합니다.
        /// </summary>
        ReadOnlyReactiveProperty<int> CurrentTurnPlayerId { get; }
        int WinnerPlayerId { get; }
        bool IsGameOver { get; }

        /// <summary>
        /// 지정된 플레이어 목록을 기반으로 게임 턴 시스템을 시작합니다.
        /// </summary>
        void StartGame(List<int> playerIds);

        /// <summary>
        /// 현재 턴을 끝마치고 다음 플레이어에게 턴 순서를 넘깁니다.
        /// </summary>
        void MoveToNextTurn();

        /// <summary>
        /// 특정 플레이어가 현재 자신의 턴을 수행할 수 있는 권한을 가졌는지 확인합니다.
        /// </summary>
        bool IsPlayerTurn(int playerId);

        bool TryEndGame(int winnerPlayerId);
    }
}
