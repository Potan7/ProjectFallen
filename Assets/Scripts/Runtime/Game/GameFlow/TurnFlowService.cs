using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Card;

namespace Runtime.Game.GameFlow
{
    public class TurnFlowService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly TurnStartService _turnStartService;
        private readonly CardFlowService _cardFlowService;
        
        public TurnFlowService(
            IGameFlowService gameFlowService,
            TurnStartService turnStartService,
            CardFlowService cardFlowService)
        {
            _gameFlowService = gameFlowService;
            _turnStartService = turnStartService;
            _cardFlowService = cardFlowService;
        }

        public async UniTask StartGameAsync(List<int> playerIds)
        {
            _gameFlowService.StartGame(playerIds);
            _cardFlowService.ServerResetActionCardLimit();

            int firstPlayerId = _gameFlowService.CurrentTurnPlayerId.CurrentValue;
            await _turnStartService.HandleTurnStartedAsync(firstPlayerId);
        }

        public async UniTask AdvanceToNextTurnAsync()
        {
            _gameFlowService.MoveToNextTurn();
            _cardFlowService.ServerResetActionCardLimit();

            int nextPlayerId = _gameFlowService.CurrentTurnPlayerId.CurrentValue;
            await _turnStartService.HandleTurnStartedAsync(nextPlayerId);
        }
    }
}
