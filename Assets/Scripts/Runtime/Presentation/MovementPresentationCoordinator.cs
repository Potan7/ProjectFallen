using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Serialization;
using Runtime.UI.GamePlay;
using UnityEngine;

namespace Runtime.Presentation
{
    public sealed class MovementPresentationCoordinator
    {
        private static readonly TimeSpan PresentationTimeout = TimeSpan.FromSeconds(5.0);

        private readonly GameUIState _gameUIState;
        private readonly HashSet<int> _readyConnectionIds = new();

        public MovementPresentationCoordinator(GameUIState gameUIState)
        {
            _gameUIState = gameUIState;
        }

        public void Reset()
        {
            _readyConnectionIds.Clear();
        }

        public void NotifyComplete(int connectionId)
        {
            _readyConnectionIds.Add(connectionId);
        }

        public async UniTask WaitForAllClientsAsync(int requiredClientCount, CancellationToken cancellationToken)
        {
            _requiredClientCount = requiredClientCount;

            using var timeoutCts = new CancellationTokenSource(PresentationTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCts.Token);

            try
            {
                await UniTask.WaitUntil(
                    this,
                    static coordinator => coordinator._readyConnectionIds.Count >= coordinator._requiredClientCount,
                    cancellationToken: linkedCts.Token);
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                Debug.LogWarning("[MovementPresentationCoordinator] Movement presentation timeout. Forcing turn transition.");
            }
        }

        private int _requiredClientCount;

        public UniTask WaitForAllClientsAsync(int requiredClientCount)
        {
            return WaitForAllClientsAsync(requiredClientCount, CancellationToken.None);
        }

        public void PlayClientPresentation(PlayerMovementData data)
        {
            _gameUIState?.OnPlayMovementPresentation.OnNext(data);
        }
    }
}
