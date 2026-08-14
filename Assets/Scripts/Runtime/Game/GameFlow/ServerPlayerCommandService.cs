using Cysharp.Threading.Tasks;
using FishNet.Connection;
using Runtime.Game.Card;
using Runtime.Game.Network;
using Runtime.Shared;
using UnityEngine;

namespace Runtime.Game.GameFlow
{
    public sealed class ServerPlayerCommandService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly PlayerControlRegistry _playerControlRegistry;
        private readonly DiceTurnService _diceTurnService;
        private readonly CardFlowService _cardFlowService;
        private readonly DraftService _draftService;
        private readonly PlayerStatisticsService _statistics;

        public ServerPlayerCommandService(
            IGameFlowService gameFlowService,
            NetworkPlayerRegistry playerRegistry,
            PlayerControlRegistry playerControlRegistry,
            DiceTurnService diceTurnService,
            CardFlowService cardFlowService,
            DraftService draftService,
            PlayerStatisticsService statistics)
        {
            _gameFlowService = gameFlowService;
            _playerRegistry = playerRegistry;
            _playerControlRegistry = playerControlRegistry;
            _diceTurnService = diceTurnService;
            _cardFlowService = cardFlowService;
            _draftService = draftService;
            _statistics = statistics;
        }

        public UniTask HandleRollDiceAsync(
            NetworkConnection caller,
            int playerId,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (_cardFlowService.IsCardUsePending ||
                _draftService.IsPlayerDraftPending(playerId))
                return UniTask.CompletedTask;

            if (!TryGetControlledTurnPlayer(caller, playerId, out _))
                return UniTask.CompletedTask;

            return _diceTurnService.HandleRollDiceAsync(
                playerId,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
        }

        public async UniTask HandleUseCardAsync(
            NetworkConnection caller,
            int playerId,
            int handCardInstanceId,
            CardUseSelection selection,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (_draftService.IsPlayerDraftPending(playerId))
                return;

            if (!TryGetControlledTurnPlayer(
                    caller,
                    playerId,
                    out NetworkPlayer player))
                return;

            if (!_playerRegistry.TryGet(selection.PlayerId, out _))
                return;

            bool used = await _cardFlowService.ServerTryUseCardAsync(
                player,
                handCardInstanceId,
                selection,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
            if (used)
                _statistics.Increment(playerId, PlayerStatistic.CardsUsed);
            if (!used)
            {
                UnityEngine.Debug.LogWarning(
                    $"[ServerPlayerCommandService] Failed to use card. PlayerId: {player.PlayerId}, HandCardInstanceId: {handCardInstanceId}");
            }
        }

        public void HandleNoCardResponse(
            NetworkConnection caller,
            int cardPlayId,
            int entryId)
        {
            if (caller == null || !caller.IsValid)
                return;

            _cardFlowService.ServerRegisterNoResponse(
                cardPlayId,
                entryId,
                caller.ClientId);
        }

        public void HandleUseCounterCard(
            NetworkConnection caller,
            int playerId,
            int handCardInstanceId,
            int cardPlayId,
            int entryId,
            CardUseSelection selection,
            INetworkGameStateBroadcaster gameStateBroadcaster)
        {
            // 대응 카드는 현재 턴이 아니라 실제 Connection의 제어권만 검사합니다.
            if (!TryGetControlledPlayer(caller, playerId, out NetworkPlayer player))
                return;

            if (!_cardFlowService.ServerTryUseCounterCard(
                    player,
                    handCardInstanceId,
                    cardPlayId,
                    entryId,
                    selection,
                    gameStateBroadcaster))
            {
                UnityEngine.Debug.LogWarning(
                    $"[ServerPlayerCommandService] Counter card rejected. " +
                    $"PlayerId: {playerId}, CardPlayId: {cardPlayId}");
            }
            else
            {
                _statistics.Increment(playerId, PlayerStatistic.CardsUsed);
            }
        }

        public bool HandleEmote(NetworkConnection caller, int playerId)
        {
            if (!TryGetControlledPlayer(caller, playerId, out _))
                return false;

            _statistics.Increment(playerId, PlayerStatistic.EmotesUsed);
            return true;
        }

        private bool TryGetControlledTurnPlayer(
            NetworkConnection caller,
            int playerId,
            out NetworkPlayer player)
        {
            player = null;

            // 클라이언트가 보낸 PlayerId는 신뢰하지 않고 세션 제어권과 현재 턴을 함께 검증한다.
            return _gameFlowService.CurrentTurnPlayerId.CurrentValue == playerId &&
                   TryGetControlledPlayer(caller, playerId, out player);
        }

        private bool TryGetControlledPlayer(
            NetworkConnection caller,
            int playerId,
            out NetworkPlayer player)
        {
            player = null;

            // 모든 플레이어 명령은 요청 Connection의 실제 제어권을 먼저 확인한다.
            return _playerControlRegistry.CanControl(caller, playerId) &&
                   _playerRegistry.TryGet(playerId, out player);
        }
    }
}
