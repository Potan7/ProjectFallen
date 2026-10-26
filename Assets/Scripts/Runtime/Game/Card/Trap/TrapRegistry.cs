using System;
using System.Collections.Generic;
using Runtime.Game.Board;

namespace Runtime.Game.Card
{
    public sealed class TrapRegistry : ITrapRegistry, IDisposable
    {
        private readonly Dictionary<BoardTileKey, List<ArmedTrapInstance>> _trapsByTile = new();
        private readonly Dictionary<int, List<ArmedTrapInstance>> _trapsByPlayer = new();
        private readonly List<ArmedTrapInstance> _globalTraps = new();
        private readonly Dictionary<int, TrapNeutralizationRecord> _lastNeutralizedByOwner = new();

        private int _nextInstanceId = 1;
        private long _nextArmedOrder = 1;

        public bool TryArm(
            int ownerPlayerId,
            int targetPlayerId,
            CardData sourceCard,
            in TrapBinding binding,
            out ArmedTrapInstance trap)
        {
            trap = null;
            if (sourceCard == null || sourceCard.trapDefinition == null)
                return false;

            TrapDefinition definition = sourceCard.trapDefinition;
            if (definition.triggerCondition == null || definition.activationCount <= 0)
                return false;

            trap = new ArmedTrapInstance(
                _nextInstanceId++,
                _nextArmedOrder++,
                ownerPlayerId,
                targetPlayerId,
                sourceCard,
                binding);

            List<ArmedTrapInstance> bucket = GetOrCreateBucket(binding);
            bucket.Add(trap);
            return true;
        }

        public void CollectAll(List<ArmedTrapInstance> results)
        {
            results.Clear();
            foreach (var traps in _trapsByTile.Values) results.AddRange(traps);
            foreach (var traps in _trapsByPlayer.Values) results.AddRange(traps);
            results.AddRange(_globalTraps);
        }

        public void CollectCandidates(TrapTriggerPayload payload, List<ArmedTrapInstance> results)
        {
            results.Clear();
            if (payload == null)
                return;

            if (payload is PlayerLandedTriggerPayload landed)
            {
                var key = new BoardTileKey(landed.SubjectPlayerId, landed.TileIndex);
                if (_trapsByTile.TryGetValue(key, out List<ArmedTrapInstance> tileTraps))
                    results.AddRange(tileTraps);
            }

            if (_trapsByPlayer.TryGetValue(payload.SubjectPlayerId, out List<ArmedTrapInstance> playerTraps))
                results.AddRange(playerTraps);

            results.AddRange(_globalTraps);
        }

        public void ConsumeForActivation(ArmedTrapInstance trap)
        {
            if (trap == null || !trap.ConsumeActivation())
                return;

            List<ArmedTrapInstance> bucket = GetBucket(trap.Binding);
            if (bucket == null)
                return;

            bucket.Remove(trap);
            if (bucket.Count == 0)
                RemoveBucket(trap.Binding);
        }

        public void PreserveNextActivation(ArmedTrapInstance trap)
        {
            trap?.PreserveNextActivation();
        }

        public void RecordNeutralized(
            int ownerPlayerId,
            CardData trapCard,
            int neutralizedByPlayerId)
        {
            if (trapCard != null && neutralizedByPlayerId >= 0)
            {
                _lastNeutralizedByOwner[ownerPlayerId] =
                    new TrapNeutralizationRecord(trapCard, neutralizedByPlayerId);
            }
        }

        public bool TryGetLastNeutralized(
            int ownerPlayerId,
            out TrapNeutralizationRecord record)
        {
            return _lastNeutralizedByOwner.TryGetValue(ownerPlayerId, out record);
        }

        public void Clear()
        {
            _trapsByTile.Clear();
            _trapsByPlayer.Clear();
            _globalTraps.Clear();
            _lastNeutralizedByOwner.Clear();
            _nextInstanceId = 1;
            _nextArmedOrder = 1;
        }

        public void Dispose()
        {
            Clear();
        }

        private List<ArmedTrapInstance> GetOrCreateBucket(in TrapBinding binding)
        {
            if (binding.Kind == TrapBindingKind.Global)
                return _globalTraps;

            if (binding.Kind == TrapBindingKind.TargetPlayer)
            {
                if (!_trapsByPlayer.TryGetValue(binding.PlayerId, out List<ArmedTrapInstance> playerBucket))
                {
                    playerBucket = new List<ArmedTrapInstance>();
                    _trapsByPlayer.Add(binding.PlayerId, playerBucket);
                }

                return playerBucket;
            }

            var key = new BoardTileKey(binding.PlayerId, binding.TileIndex);
            if (!_trapsByTile.TryGetValue(key, out List<ArmedTrapInstance> tileBucket))
            {
                tileBucket = new List<ArmedTrapInstance>();
                _trapsByTile.Add(key, tileBucket);
            }

            return tileBucket;
        }

        private List<ArmedTrapInstance> GetBucket(in TrapBinding binding)
        {
            if (binding.Kind == TrapBindingKind.Global)
                return _globalTraps;

            if (binding.Kind == TrapBindingKind.TargetPlayer)
            {
                _trapsByPlayer.TryGetValue(binding.PlayerId, out List<ArmedTrapInstance> playerBucket);
                return playerBucket;
            }

            _trapsByTile.TryGetValue(
                new BoardTileKey(binding.PlayerId, binding.TileIndex),
                out List<ArmedTrapInstance> tileBucket);
            return tileBucket;
        }

        private void RemoveBucket(in TrapBinding binding)
        {
            if (binding.Kind == TrapBindingKind.Global)
                return;

            if (binding.Kind == TrapBindingKind.TargetPlayer)
            {
                _trapsByPlayer.Remove(binding.PlayerId);
                return;
            }

            _trapsByTile.Remove(new BoardTileKey(binding.PlayerId, binding.TileIndex));
        }
    }
}
