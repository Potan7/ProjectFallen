using Cysharp.Threading.Tasks;
using FishNet.Connection;
using Runtime.Game.Card;
using Runtime.Game.Network;
using UnityEngine;

namespace Runtime.Game.GameFlow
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

        public UniTask HandleDebugRollDiceAsync(
            NetworkConnection caller,
            int forcedDiceResult,
            int requiredClientCount,
            INetworkGameStateBroadcaster gameStateBroadcaster,
            INetworkMovementBroadcaster movementBroadcaster)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (caller == null || !caller.IsValid)
                return UniTask.CompletedTask;

            int playerId = caller.ClientId;
            if (!_playerRegistry.TryGet(playerId, out _))
                return UniTask.CompletedTask;

            return _diceTurnService.HandleForcedRollDiceAsync(
                playerId,
                forcedDiceResult,
                requiredClientCount,
                gameStateBroadcaster,
                movementBroadcaster);
#else
            return UniTask.CompletedTask;
#endif
        }

        public async UniTask HandleUseCardAsync(
            NetworkConnection caller,
            int handCardInstanceId,
            CardUseSelection selection,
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

            if (!_playerRegistry.TryGet(selection.PlayerId, out _))
                return;

            bool used = await _cardFlowService.ServerTryUseCardAsync(
                player,
                handCardInstanceId,
                selection,
                requiredClientCount,
                movementBroadcaster);
            if (!used)
            {
                UnityEngine.Debug.LogWarning(
                    $"[ServerPlayerCommandService] Failed to use card. PlayerId: {player.PlayerId}, HandCardInstanceId: {handCardInstanceId}");
            }
        }
    }
}
