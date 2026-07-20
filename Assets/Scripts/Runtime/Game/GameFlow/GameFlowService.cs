using System.Collections.Generic;
using R3;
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

        /// <summary>
        /// 플레이어 목록을 등록하고 턴의 인덱스를 초기화하여 게임을 구동합니다.
        /// </summary>
        public void StartGame(List<int> playerIds)
        {
            _playerIds = playerIds;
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
            if (_playerIds == null || _playerIds.Count == 0) return;
            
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
            return _currentTurnPlayerId.Value == playerId;
        }
    }
}
