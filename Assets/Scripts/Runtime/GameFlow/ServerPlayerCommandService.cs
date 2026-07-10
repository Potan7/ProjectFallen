using Cysharp.Threading.Tasks;
using FishNet.Connection;
using Runtime.Card;
using Runtime.Network;
using UnityEngine;

namespace Runtime.GameFlow
{
    public sealed class ServerPlayerCommandService
    {
        private readonly IGameFlowService _gameFlowService;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly DiceTurnService _diceTurnService;
        private readonly CardFlowService _cardFlowService;

        public ServerPlayerCommandService(
            IGameFlowService gameFlowService,
            NetworkPlayerRegistry playerRegistry,
            DiceTurnService diceTurnService,
            CardFlowService cardFlowService)
        {
            _gameFlowService = gameFlowService;
            _playerRegistry = playerRegistry;
            _diceTurnService = diceTurnService;
            _cardFlowService = cardFlowService;
        }

        public UniTask HandleRollDiceAsync(
            int playerId,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            return _diceTurnService.HandleRollDiceAsync(
                playerId,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
        }

        public async UniTask HandleUseCardAsync(
            NetworkConnection caller,
            int handCardInstanceId,
            int selectedTargetPlayerId,
            int requiredClientCount,
            INetworkMovementBroadcaster movementBroadcaster)
        {
            if (caller == null || !caller.IsValid)
                return;

            int playerId = caller.ClientId;
            if (_gameFlowService.CurrentTurnPlayerId.CurrentValue != playerId)
                return;

            if (!_playerRegistry.TryGet(playerId, out NetworkPlayer player))
                return;

            if (!_playerRegistry.TryGet(selectedTargetPlayerId, out _))
                return;

            bool used = await _cardFlowService.ServerTryUseCardAsync(
                player,
                handCardInstanceId,
                selectedTargetPlayerId,
                requiredClientCount,
                movementBroadcaster);
            if (!used)
            {
                Debug.LogWarning(
                    $"[ServerPlayerCommandService] Failed to use card. PlayerId: {player.PlayerId}, HandCardInstanceId: {handCardInstanceId}");
            }
        }
    }
}
