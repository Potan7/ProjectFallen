using System.Collections.Generic;
using UnityEngine;

namespace ProjectFallen.Runtime.GameFlow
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

        /// <summary>
        /// 현재 턴 소유자의 플레이어 ID를 반환합니다. 
        /// 게임이 정상 시작되지 않았거나 참여 플레이어가 없다면 -1을 반환합니다.
        /// </summary>
        public int CurrentTurnPlayerId
        {
            get
            {
                if (_playerIds == null || _playerIds.Count == 0) return -1;
                return _playerIds[_currentTurnIndex];
            }
        }

        /// <summary>
        /// 플레이어 목록을 등록하고 턴의 인덱스를 초기화하여 게임을 구동합니다.
        /// </summary>
        public void StartGame(List<int> playerIds)
        {
            _playerIds = new List<int>(playerIds);
            _currentTurnIndex = 0; // 시작 시 목록의 가장 첫 플레이어부터 시작
            Debug.Log($"[GameFlowService] Game started. First turn player: {CurrentTurnPlayerId}");
        }

        /// <summary>
        /// 현재 턴을 종료시키고 다음 플레이어 인덱스로 넘어갑니다.
        /// 목록 크기를 넘어설 경우 첫 번째 플레이어로 순환되도록 나머지 연산(Modulo)을 사용합니다.
        /// </summary>
        public void EndTurn()
        {
            if (_playerIds == null || _playerIds.Count == 0) return;
            
            // 턴 인덱스를 한 칸 이동시키되, 플레이어 수의 범위 안에서 순환하도록 연산
            _currentTurnIndex = (_currentTurnIndex + 1) % _playerIds.Count;
            Debug.Log($"[GameFlowService] Turn ended. Next turn player: {CurrentTurnPlayerId}");
        }

        /// <summary>
        /// 인자로 들어온 플레이어 ID가 현재 턴의 주인인지 확인합니다.
        /// </summary>
        public bool IsPlayerTurn(int playerId)
        {
            return CurrentTurnPlayerId == playerId;
        }
    }
}
