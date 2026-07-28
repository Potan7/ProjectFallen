using System;
using R3;
using Runtime.Shared;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class LocalPlayerContext : IDisposable
    {
        private readonly NetworkSession _networkSession;
        private readonly PlayerControlRegistry _playerControlRegistry;
        private readonly ReactiveProperty<int> _activePlayerId = new(-1);

        private int _localClientId = -1;
        private int _currentTurnPlayerId = -1;

        public LocalPlayerContext(
            NetworkSession networkSession,
            PlayerControlRegistry playerControlRegistry)
        {
            _networkSession = networkSession;
            _playerControlRegistry = playerControlRegistry;
        }

        public ReadOnlyReactiveProperty<int> ActivePlayerId => _activePlayerId;
        public int CurrentPlayerId => _activePlayerId.Value;

        public void Initialize(int localClientId)
        {
            _localClientId = localClientId;

            // 온라인에서는 Connection이 제어하는 유일한 플레이어를 기본 조작 대상으로 사용한다.
            if (_networkSession.Mode == GameSessionMode.LocalHotseat)
            {
                TryApplyHotseatTurn();
                return;
            }

            var controlledPlayerIds =
                _playerControlRegistry.GetControlledPlayerIds(localClientId);
            if (controlledPlayerIds.Count > 0)
                _activePlayerId.Value = controlledPlayerIds[0];
        }

        public void ApplyCurrentTurn(int playerId)
        {
            _currentTurnPlayerId = playerId;
            TryApplyHotseatTurn();
        }

        public bool TrySelectControlledPlayer(int playerId)
        {
            if (!_playerControlRegistry.CanControl(_localClientId, playerId))
                return false;

            // 로컬 선택은 표시/입력 대상만 바꾸며 서버의 현재 턴은 변경하지 않는다.
            _activePlayerId.Value = playerId;
            return true;
        }

        public bool CanControl(int playerId)
        {
            return _playerControlRegistry.CanControl(_localClientId, playerId);
        }

        private void TryApplyHotseatTurn()
        {
            // Network 초기화와 첫 턴 동기화 순서가 달라도 두 값이 준비된 시점에 활성화한다.
            if (_networkSession.Mode == GameSessionMode.LocalHotseat &&
                _playerControlRegistry.CanControl(
                    _localClientId,
                    _currentTurnPlayerId))
            {
                _activePlayerId.Value = _currentTurnPlayerId;
            }
        }

        public void Dispose()
        {
            _activePlayerId.Dispose();
        }
    }
}
