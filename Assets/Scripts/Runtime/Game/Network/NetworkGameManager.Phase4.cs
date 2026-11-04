using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using FishNet.Object;
using Runtime.Game.Card;
using Runtime.Game.UI.GamePlay;
using VContainer;

namespace Runtime.Game.Network
{
    public sealed partial class NetworkGameManager : IPhase4ChoiceBroadcaster
    {
        private readonly Queue<Phase4ClientChoiceRequest> _phase4ChoiceQueue = new();
        private readonly HashSet<int> _cancelledPhase4Requests = new();
        private Phase4CardStateService _phase4CardState;
        private UICardTargetSelector _phase4TargetSelector;
        private bool _isProcessingPhase4Choices;
        private int _activePhase4RequestId = -1;

        [Inject]
        public void ConstructPhase4(
            Phase4CardStateService phase4CardState,
            UICardTargetSelector targetSelector)
        {
            _phase4CardState = phase4CardState;
            _phase4TargetSelector = targetSelector;
            _phase4CardState.AttachBroadcaster(this);
        }

        [Server]
        public void RequestPhase4Choice(
            int requestId,
            int playerId,
            Phase4ChoicePrompt prompt)
        {
            if (_playerRegistry.TryGet(playerId, out NetworkPlayer player))
            {
                if (player.IsBot)
                    _phase4CardState.TrySubmitChoice(requestId, playerId, UnityEngine.Random.Range(0, 2));
                else
                    TargetRequestPhase4Choice(player.Owner, requestId, playerId, prompt);
            }
        }

        [Server]
        public void SetEvenTileIndicator(
            int instanceId,
            int ownerPlayerId,
            int playerId,
            int tileIndex,
            bool visible)
        {
            if (!visible)
            {
                RpcRemoveTrapCard(
                    instanceId,
                    true,
                    playerId,
                    tileIndex,
                    ownerPlayerId);
                return;
            }

            RpcUpsertTrapCard(
                instanceId,
                ownerPlayerId,
                true,
                playerId,
                tileIndex);

            if (TryGetPlayerConnection(ownerPlayerId, out NetworkConnection owner))
            {
                TargetUpsertTrapCard(
                    owner,
                    instanceId,
                    ownerPlayerId,
                    true,
                    playerId,
                    tileIndex,
                    "core:this_is_even");
            }
        }

        [Server]
        public void CancelPhase4Choice(int requestId, int playerId)
        {
            if (_playerRegistry.TryGet(playerId, out NetworkPlayer player) && !player.IsBot)
                TargetCancelPhase4Choice(player.Owner, requestId);
        }

        [TargetRpc]
        private void TargetRequestPhase4Choice(
            NetworkConnection target,
            int requestId,
            int playerId,
            Phase4ChoicePrompt prompt)
        {
            _phase4ChoiceQueue.Enqueue(
                new Phase4ClientChoiceRequest(requestId, playerId, prompt));
            ProcessPhase4ChoiceQueueAsync().Forget();
        }

        [TargetRpc]
        private void TargetCancelPhase4Choice(NetworkConnection target, int requestId)
        {
            _cancelledPhase4Requests.Add(requestId);
            if (_activePhase4RequestId == requestId)
                _phase4TargetSelector.Cancel();
        }

        private async UniTaskVoid ProcessPhase4ChoiceQueueAsync()
        {
            if (_isProcessingPhase4Choices)
                return;

            _isProcessingPhase4Choices = true;
            try
            {
                while (_phase4ChoiceQueue.Count > 0)
                {
                    Phase4ClientChoiceRequest request = _phase4ChoiceQueue.Dequeue();
                    if (_cancelledPhase4Requests.Remove(request.RequestId))
                        continue;

                    _activePhase4RequestId = request.RequestId;
                    _localPlayerContext.TrySelectControlledPlayer(request.PlayerId);
                    int choice = await _phase4TargetSelector.SelectChoiceAsync(
                        request.Prompt,
                        destroyCancellationToken);
                    CmdSubmitPhase4Choice(request.RequestId, request.PlayerId, choice);
                    _activePhase4RequestId = -1;
                }
            }
            catch (System.OperationCanceledException)
            {
                _phase4ChoiceQueue.Clear();
                _cancelledPhase4Requests.Clear();
            }
            finally
            {
                _activePhase4RequestId = -1;
                _localPlayerContext.ApplyCurrentTurn(_syncCurrentPlayerId.Value);
                _isProcessingPhase4Choices = false;
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void CmdSubmitPhase4Choice(
            int requestId,
            int playerId,
            int choice,
            NetworkConnection caller = null)
        {
            if (!CanAcceptGameInput(caller)) return;
            if (caller is not { IsValid: true } ||
                !_playerRegistry.TryGet(playerId, out NetworkPlayer player) ||
                player.Owner.ClientId != caller.ClientId)
            {
                return;
            }

            _phase4CardState.TrySubmitChoice(requestId, playerId, choice);
        }

        private readonly struct Phase4ClientChoiceRequest
        {
            public int RequestId { get; }
            public int PlayerId { get; }
            public Phase4ChoicePrompt Prompt { get; }

            public Phase4ClientChoiceRequest(
                int requestId,
                int playerId,
                Phase4ChoicePrompt prompt)
            {
                RequestId = requestId;
                PlayerId = playerId;
                Prompt = prompt;
            }
        }
    }
}
