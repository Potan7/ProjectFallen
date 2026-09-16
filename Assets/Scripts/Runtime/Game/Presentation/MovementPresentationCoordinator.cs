using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using Runtime.Game.UI.GamePlay;
using UnityEngine;

namespace Runtime.Game.Presentation
{
    public sealed class MovementPresentationCoordinator
    {
        private static readonly TimeSpan PresentationTimeout = TimeSpan.FromSeconds(5.0);

        private readonly GameUIState _gameUIState;
        private int _nextPresentationId = 1;
        private readonly Dictionary<int, HashSet<int>> _readyConnectionsByPresentation = new();

        public MovementPresentationCoordinator(GameUIState gameUIState)
        {
            _gameUIState = gameUIState;
        }

        public void Begin(int presentationId)
        {
            _readyConnectionsByPresentation[presentationId] = new HashSet<int>();
        }

        public int BeginNext()
        {
            int id = _nextPresentationId++;
            if (_nextPresentationId <= 0)
                _nextPresentationId = 1;
            Begin(id);
            return id;
        }

        public void NotifyComplete(int presentationId, int connectionId)
        {
            if (_readyConnectionsByPresentation.TryGetValue(presentationId, out HashSet<int> connections))
                connections.Add(connectionId);
        }

        public async UniTask WaitForAllClientsAsync(
            int presentationId,
            int requiredClientCount,
            CancellationToken cancellationToken)
        {
            using var timeoutCts = new CancellationTokenSource(PresentationTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCts.Token);

            try
            {
                await UniTask.WaitUntil(
                    (this, presentationId, requiredClientCount),
                    static state => state.Item1.IsComplete(state.presentationId, state.requiredClientCount),
                    cancellationToken: linkedCts.Token);
            }
            catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
            {
                UnityEngine.Debug.LogWarning("[MovementPresentationCoordinator] Movement presentation timeout. Forcing turn transition.");
            }
            finally
            {
                _readyConnectionsByPresentation.Remove(presentationId);
            }
        }

        public void PlayClientPresentation(PlayerMovementData data)
        {
            _gameUIState?.OnPlayMovementPresentation.OnNext(data);
        }

        private bool IsComplete(int presentationId, int requiredClientCount)
        {
            return _readyConnectionsByPresentation.TryGetValue(
                       presentationId,
                       out HashSet<int> connections) &&
                   connections.Count >= requiredClientCount;
        }
    }
}
