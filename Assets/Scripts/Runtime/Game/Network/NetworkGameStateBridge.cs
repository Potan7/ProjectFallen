using System.Collections.Generic;
using Runtime.Game.Board;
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
        private readonly BoardGeneratorView _boardGeneratorView;
        private readonly List<HandCard> _decodedHand = new();

        public NetworkGameStateBridge(
            GameUIState gameUIState,
            LocalPlayerContext localPlayerContext,
            ClientPlayerHandStore playerHandStore,
            ICardDatabase cardDatabase,
            BoardGeneratorView boardGeneratorView)
        {
            _gameUIState = gameUIState;
            _localPlayerContext = localPlayerContext;
            _playerHandStore = playerHandStore;
            _cardDatabase = cardDatabase;
            _boardGeneratorView = boardGeneratorView;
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

        public void ApplyWinner(int winnerPlayerId)
        {
            _gameUIState.WinnerPlayerId.Value = winnerPlayerId;
        }

        public void ApplyPlayerPosition(int playerId, int position)
        {
            if (_gameUIState.PlayerPositions.TryGetValue(
                    playerId,
                    out int currentPosition) &&
                currentPosition == position)
            {
                return;
            }

            // 호스트에서 서버/클라이언트 콜백이 모두 들어와도 한 번만 UI 변경을 발행합니다.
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

        public void ApplyTrapIndicator(
            int linePlayerId,
            int tileIndex,
            bool visible,
            bool isSecret)
        {
            PlayerBoardInfo boardInfo = _boardGeneratorView.GetPlayerBoardInfo(linePlayerId);
            if (boardInfo.IsEmpty || tileIndex < 0 || tileIndex >= boardInfo.TileSpan.Length)
            {
                UnityEngine.Debug.LogWarning(
                    $"[NetworkGameStateBridge] Trap tile not found. PlayerId: {linePlayerId}, TileIndex: {tileIndex}.");
                return;
            }

            // RPC 수신 범위에 맞는 공개 또는 비공개 함정 개수만 갱신합니다.
            boardInfo.TileSpan[tileIndex].SetTrapIndicatorVisible(visible, isSecret);
        }
    }
}
