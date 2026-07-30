using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.Serialization;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.Network
{
    public sealed class NetworkGameStateBridge
    {
        private readonly GameUIState _gameUIState;
        private readonly LocalPlayerContext _localPlayerContext;
        private readonly ClientPlayerHandStore _playerHandStore;
        private readonly ICardDatabase _cardDatabase;
        private readonly List<HandCard> _decodedHand = new();

        public NetworkGameStateBridge(
            GameUIState gameUIState,
            LocalPlayerContext localPlayerContext,
            ClientPlayerHandStore playerHandStore,
            ICardDatabase cardDatabase)
        {
            _gameUIState = gameUIState;
            _localPlayerContext = localPlayerContext;
            _playerHandStore = playerHandStore;
            _cardDatabase = cardDatabase;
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

        public void ApplyNetworkPlayerHand(
            int playerId,
            NetworkHandCard[] networkHandCards)
        {
            _decodedHand.Clear();
            for (int i = 0; i < networkHandCards.Length; i++)
            {
                NetworkHandCard networkCard = networkHandCards[i];
                if (!_cardDatabase.TryGetNamespaceId(
                        networkCard.CardHash,
                        out string namespaceId))
                {
                    UnityEngine.Debug.LogError(
                        $"[NetworkGameStateBridge] Unknown network card ID: " +
                        $"{networkCard.CardHash:X16}.");
                    continue;
                }

                _decodedHand.Add(new HandCard(networkCard.InstanceId, namespaceId));
            }

            // 네트워크 해시는 수신 경계에서 바로 Namespace ID로 복원한다.
            _playerHandStore.UpdateHand(playerId, _decodedHand);
        }
    }
}
