using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.Network
{
    public sealed class NetworkGameStateBridge
    {
        private readonly GameUIState _gameUIState;
        private readonly List<HandCard> _handBufferA = new();
        private readonly List<HandCard> _handBufferB = new();
        private bool _useBufferA = true;

        public NetworkGameStateBridge(GameUIState gameUIState)
        {
            _gameUIState = gameUIState;
        }

        public void ApplyCurrentTurnPlayer(int playerId)
        {
            _gameUIState.CurrentTurnPlayerId.Value = playerId;
        }

        public void ApplyLastDiceResult(int diceResult)
        {
            _gameUIState.LastDiceResult.Value = diceResult;
        }

        public void ApplyPlayerPosition(int playerId, int position)
        {
            _gameUIState.PlayerPositions[playerId] = position;
        }

        public void ApplyLocalHand(List<HandCard> handCards)
        {
            List<HandCard> targetList = _useBufferA ? _handBufferA : _handBufferB;
            targetList.Clear();
            targetList.AddRange(handCards);

            _gameUIState.LocalPlayerHand.Value = targetList;
            _useBufferA = !_useBufferA;
        }
    }
}
