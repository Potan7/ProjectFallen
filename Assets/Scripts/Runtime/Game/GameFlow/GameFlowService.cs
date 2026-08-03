using System.Collections.Generic;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.Network;
using UnityEngine;

namespace Runtime.Game.GameFlow
{
    /// <summary>
    /// IGameFlowService의 구현체.
    /// 턴의 순환 구조와 소유권 검증을 캡슐화하며, VContainer에 등록되어 생명주기가 제어됩니다.
    /// </summary>
    public class GameFlowService : IGameFlowService
    {
        // 게임에 참여하는 플레이어 고유 ID 목록
        private List<int> _playerIds = new List<int>();
        
        // 현재 플레이어 목록 중 누구의 턴인지를 나타내는 인덱스 (0-indexed)
        private int _currentTurnIndex = 0;
        private readonly ReactiveProperty<int> _currentTurnPlayerId = new ReactiveProperty<int>(-1);
        public ReadOnlyReactiveProperty<int> CurrentTurnPlayerId => _currentTurnPlayerId;
        public int WinnerPlayerId { get; private set; } = -1;
        public bool IsGameOver => WinnerPlayerId >= 0;

        /// <summary>
        /// 플레이어 목록을 등록하고 턴의 인덱스를 초기화하여 게임을 구동합니다.
        /// </summary>
        public void StartGame(List<int> playerIds)
        {
            _playerIds = playerIds;
            WinnerPlayerId = -1;
            _currentTurnIndex = 0; // 시작 시 목록의 가장 첫 플레이어부터 시작
            _currentTurnPlayerId.Value = _playerIds[_currentTurnIndex];
            UnityEngine.Debug.Log($"[GameFlowService] Game started. First turn player: {_currentTurnPlayerId.Value}");
        }

        /// <summary>
        /// 현재 턴을 종료시키고 다음 플레이어 인덱스로 넘어갑니다.
        /// 목록 크기를 넘어설 경우 첫 번째 플레이어로 순환되도록 나머지 연산(Modulo)을 사용합니다.
        /// </summary>
        public void MoveToNextTurn()
        {
            if (IsGameOver || _playerIds == null || _playerIds.Count == 0) return;
            
            // 턴 인덱스를 한 칸 이동시키되, 플레이어 수의 범위 안에서 순환하도록 연산
            _currentTurnIndex = (_currentTurnIndex + 1) % _playerIds.Count;
            _currentTurnPlayerId.Value = _playerIds[_currentTurnIndex];
            UnityEngine.Debug.Log($"[GameFlowService] Turn ended. Next turn player: {_currentTurnPlayerId.Value}");
        }

        /// <summary>
        /// 인자로 들어온 플레이어 ID가 현재 턴의 주인인지 확인합니다.
        /// </summary>
        public bool IsPlayerTurn(int playerId)
        {
            return !IsGameOver && _currentTurnPlayerId.Value == playerId;
        }

        public bool TryEndGame(int winnerPlayerId)
        {
            if (IsGameOver || winnerPlayerId < 0)
                return false;

            // 턴 ID도 무효화해 승리 연출 중 들어오는 추가 명령을 서버에서 차단합니다.
            WinnerPlayerId = winnerPlayerId;
            _currentTurnPlayerId.Value = -1;
            UnityEngine.Debug.Log($"[GameFlowService] Game ended. Winner: {winnerPlayerId}");
            return true;
        }
    }

    public sealed class VictoryService
    {
        private readonly IBoardService _boardService;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly IGameFlowService _gameFlowService;

        public VictoryService(
            IBoardService boardService,
            NetworkPlayerRegistry playerRegistry,
            IGameFlowService gameFlowService)
        {
            _boardService = boardService;
            _playerRegistry = playerRegistry;
            _gameFlowService = gameFlowService;
        }

        public bool TryResolve(
            GameplayResolutionOutput output,
            out int winnerPlayerId)
        {
            winnerPlayerId = -1;
            if (output == null || _gameFlowService.IsGameOver)
                return false;

            for (int i = 0; i < output.Movements.Count; i++)
            {
                int playerId = output.Movements[i].PlayerId;
                if (!_playerRegistry.TryGet(playerId, out NetworkPlayer player) ||
                    !_boardService.HasReachedGoal(player.CurrentPosition.Value))
                {
                    continue;
                }

                // 함정까지 처리된 서버 최종 위치가 결승 칸일 때만 승리를 확정합니다.
                if (_gameFlowService.TryEndGame(playerId))
                {
                    winnerPlayerId = playerId;
                    return true;
                }
            }

            return false;
        }
    }
}
