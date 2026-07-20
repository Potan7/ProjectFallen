using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace Runtime.Game.GameFlow
{
    public class TurnFlowService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly TurnStartService _turnStartService;
        
        public TurnFlowService(
            IGameFlowService gameFlowService,
            TurnStartService turnStartService)
        {
            _gameFlowService = gameFlowService;
            _turnStartService = turnStartService;
        }

        public async UniTask StartGameAsync(List<int> playerIds)
        {
            _gameFlowService.StartGame(playerIds);

            int firstPlayerId = _gameFlowService.CurrentTurnPlayerId.CurrentValue;
            await _turnStartService.HandleTurnStartedAsync(firstPlayerId);
        }

        public async UniTask AdvanceToNextTurnAsync()
        {
            _gameFlowService.MoveToNextTurn();

            int nextPlayerId = _gameFlowService.CurrentTurnPlayerId.CurrentValue;
            await _turnStartService.HandleTurnStartedAsync(nextPlayerId);
        }
    }
}