using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.Network
{
    public sealed class NetworkGameStateBridge
    {
        private readonly GameUIState _gameUIState;
        private readonly LocalPlayerContext _localPlayerContext;
        private readonly ClientPlayerHandStore _playerHandStore;

        public NetworkGameStateBridge(
            GameUIState gameUIState,
            LocalPlayerContext localPlayerContext,
            ClientPlayerHandStore playerHandStore)
        {
            _gameUIState = gameUIState;
            _localPlayerContext = localPlayerContext;
            _playerHandStore = playerHandStore;
        }

        public void ApplyCurrentTurnPlayer(int playerId)
        {
            _gameUIState.CurrentTurnPlayerId.Value = playerId;
            _localPlayerContext.ApplyCurrentTurn(playerId);
        }

        public void ApplyLastDiceResult(int diceResult)
        {
            _gameUIState.LastDiceResult.Value = diceResult;
        }

        public void ApplyPlayerPosition(int playerId, int position)
        {
            _gameUIState.PlayerPositions[playerId] = position;
        }

        public void ApplyPlayerHand(int playerId, List<HandCard> handCards)
        {
            _playerHandStore.UpdateHand(playerId, handCards);
        }
    }
}
