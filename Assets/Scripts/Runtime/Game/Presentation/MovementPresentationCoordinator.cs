using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Runtime.Game.Serialization;
using Runtime.Game.GameFlow;
using Runtime.Game.UI.GamePlay;
using UnityEngine;

namespace Runtime.Game.Presentation
{
    public sealed class MovementPresentationCoordinator
    {
        private readonly GameUIState _gameUIState;
        private readonly GameSessionSettings _settings;
        private int _nextPresentationId = 1;
        private readonly Dictionary<int, HashSet<int>> _readyConnectionsByPresentation = new();

        public MovementPresentationCoordinator(GameUIState gameUIState, GameSessionSettings settings)
        {
            _gameUIState = gameUIState;
            _settings = settings;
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
            CancellationToken cancellationToken,
            double timeoutSeconds = 5.0)
        {
            double deadline = _settings.GameTime + timeoutSeconds;

            try
            {
                await UniTask.WaitUntil(
                    () => !_settings.IsPaused && (IsComplete(presentationId, requiredClientCount) || _settings.GameTime >= deadline),
                    cancellationToken: cancellationToken);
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

        public void RebindClient(int oldClientId, int newClientId)
        {
            foreach (HashSet<int> ready in _readyConnectionsByPresentation.Values)
            {
                ready.Remove(oldClientId);
                ready.Add(newClientId);
            }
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
