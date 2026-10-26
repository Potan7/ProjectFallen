using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;

namespace Runtime.Game.GameFlow
{
    public enum GameTurnPhase { CardSelection, Action, Dice, Movement }

    public class TurnFlowService
    {
        public GameTurnPhase Phase { get; private set; }
        public event Action<GameTurnPhase> PhaseChanged;

        public void SetPhase(GameTurnPhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        private const int MaxConsecutiveSkippedTurns = 32;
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

            await StartNextAvailableTurnAsync();
        }

        public async UniTask AdvanceToNextTurnAsync(
            INetworkGameStateBroadcaster gameBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            _gameFlowService.MoveToNextTurn();
            _cardFlowService.ServerResetActionCardLimit();

            await StartNextAvailableTurnAsync(gameBroadcaster, movementBroadcaster);
        }

        private async UniTask StartNextAvailableTurnAsync(
            INetworkGameStateBroadcaster gameBroadcaster = null,
            INetworkMovementBroadcaster movementBroadcaster = null)
        {
            for (int i = 0; i < MaxConsecutiveSkippedTurns; i++)
            {
                SetPhase(GameTurnPhase.CardSelection);
                int playerId = _gameFlowService.CurrentTurnPlayerId.CurrentValue;
                if (!await _turnStartService.HandleTurnStartedAsync(
                        playerId,
                        gameBroadcaster,
                        movementBroadcaster))
                {
                    SetPhase(GameTurnPhase.Action);
                    return;
                }

                _gameFlowService.MoveToNextTurn();
                _cardFlowService.ServerResetActionCardLimit();
            }
        }
    }
}
