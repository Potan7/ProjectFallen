using System;
using System.Collections.Generic;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using UnityEngine;

namespace Runtime.Game.GameFlow
{
    // 범위 수명, 이동 제한과 추종은 카드와 무관한 서버 규칙으로 처리합니다.
    public sealed class MovementRangeEffectService
    {
        private readonly List<PersistentCardEffectState> _effects = new();
        public event Action Changed;

        public void Add(string sourceNamespaceId, int ownerPlayerId, int radius, int ownerTurns)
        {
            if (radius <= 0 || ownerTurns <= 0)
                throw new ArgumentOutOfRangeException(nameof(radius));
            _effects.RemoveAll(effect => effect.PlayerId == ownerPlayerId && effect.SourceNamespaceId == sourceNamespaceId);
            _effects.Add(new PersistentCardEffectState
            {
                Kind = PersistentCardEffectKind.MovementRange,
                SourceNamespaceId = sourceNamespaceId,
                PlayerId = ownerPlayerId,
                BlockRadius = radius,
                RemainingTurns = ownerTurns,
            });
            Changed?.Invoke();
        }

        public int CountSource(string sourceNamespaceId) =>
            _effects.FindAll(effect => effect.SourceNamespaceId == sourceNamespaceId).Count;

        public void ProcessTurnStarted(int playerId)
        {
            bool changed = false;
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                var effect = _effects[i];
                if (effect.PlayerId != playerId) continue;
                changed = true;
                if (--effect.RemainingTurns <= 0) _effects.RemoveAt(i);
                else _effects[i] = effect;
            }
            if (changed) Changed?.Invoke();
        }

        public void CollectPersistentEffects(List<PersistentCardEffectState> results) => results.AddRange(_effects);

        public int ClampDestination(int playerId, int currentPosition, int destination, NetworkPlayerRegistry players)
        {
            if (destination == currentPosition) return destination;
            bool forward = destination > currentPosition;
            int boundary = forward ? int.MaxValue : int.MinValue;
            foreach (var effect in _effects)
            {
                if (effect.PlayerId == playerId || !players.TryGet(effect.PlayerId, out NetworkPlayer caster)) continue;
                int minimum = caster.CurrentPosition.Value - effect.BlockRadius;
                int maximum = caster.CurrentPosition.Value + effect.BlockRadius;
                if (forward && currentPosition <= maximum && destination >= minimum)
                    boundary = Mathf.Min(boundary, maximum);
                else if (!forward && currentPosition >= minimum && destination <= maximum)
                    boundary = Mathf.Max(boundary, minimum);
            }
            return forward ? Mathf.Min(destination, boundary) : Mathf.Max(destination, boundary);
        }

        public bool TryGetFollowerDestination(int ownerPlayerId, int ownerFrom, int ownerTo, int followerPosition, out int destination)
        {
            destination = followerPosition;
            foreach (var effect in _effects)
            {
                if (effect.PlayerId != ownerPlayerId || !effect.ContainsPosition(ownerFrom, followerPosition)) continue;
                if (ownerTo > ownerFrom) destination = Mathf.Max(destination, ownerTo - effect.BlockRadius);
                else if (ownerTo < ownerFrom) destination = Mathf.Min(destination, ownerTo + effect.BlockRadius);
            }
            return destination != followerPosition;
        }

        public MovementPathStep[] BuildBlockedPath(int playerId, int from, int requestedDestination,
            MovementType moveType, NetworkPlayerRegistry players, out int destination)
        {
            destination = ClampDestination(playerId, from, requestedDestination, players);
            if (destination == requestedDestination) return null;
            var steps = new List<MovementPathStep>();
            if (moveType == MovementType.WalkAndJump)
            {
                int position = from;
                int direction = Math.Sign(requestedDestination - from);
                // 실패한 전진도 이동 횟수를 소비합니다. 되돌림을 새 이동 요청으로 재귀 호출하지 않습니다.
                for (int i = 0; i < Math.Abs(requestedDestination - from); i++)
                {
                    int attempted = position + direction;
                    int resolved = ClampDestination(playerId, position, attempted, players);
                    steps.Add(new MovementPathStep { ToIndex = attempted, MoveType = moveType });
                    if (attempted != resolved)
                        steps.Add(new MovementPathStep { ToIndex = resolved, MoveType = MovementType.Slide });
                    position = resolved;
                }
                destination = position;
            }
            else
            {
                steps.Add(new MovementPathStep { ToIndex = requestedDestination, MoveType = moveType });
                steps.Add(new MovementPathStep { ToIndex = destination, MoveType = MovementType.Slide });
            }
            return steps.ToArray();
        }

        public void Clear()
        {
            _effects.Clear();
            Changed?.Invoke();
        }
    }
}
