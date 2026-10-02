using System;
using System.Collections.Generic;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    public enum CantGoTurnResult
    {
        None,
        Skip,
        Activate,
    }

    public readonly struct GambleState
    {
        public int OwnerPlayerId { get; }
        public int TargetPlayerId { get; }
        public int Prediction { get; }

        public GambleState(int ownerPlayerId, int targetPlayerId, int prediction)
        {
            OwnerPlayerId = ownerPlayerId;
            TargetPlayerId = targetPlayerId;
            Prediction = prediction;
        }
    }

    public sealed class Phase2CardStateService
    {
        private sealed class CantGoState
        {
            public int TargetPlayerId;
            public int SkipsRemaining;
        }

        private readonly Dictionary<int, CantGoState> _cantGoByCaster = new();
        private readonly List<GambleState> _gambles = new();
        public event Action PersistentEffectsChanged;

        public void ArmCantGo(int casterPlayerId, int targetPlayerId)
        {
            _cantGoByCaster[casterPlayerId] = new CantGoState
            {
                TargetPlayerId = targetPlayerId,
                SkipsRemaining = 2,
            };
            PersistentEffectsChanged?.Invoke();
        }

        public CantGoTurnResult ProcessTurnStart(int playerId, out int targetPlayerId)
        {
            targetPlayerId = -1;
            if (!_cantGoByCaster.TryGetValue(playerId, out CantGoState state))
                return CantGoTurnResult.None;

            targetPlayerId = state.TargetPlayerId;
            if (state.SkipsRemaining > 0)
            {
                state.SkipsRemaining--;
                PersistentEffectsChanged?.Invoke();
                return CantGoTurnResult.Skip;
            }

            _cantGoByCaster.Remove(playerId);
            PersistentEffectsChanged?.Invoke();
            return CantGoTurnResult.Activate;
        }

        public void ArmGamble(int ownerPlayerId, int targetPlayerId, int prediction)
        {
            _gambles.Add(new GambleState(ownerPlayerId, targetPlayerId, prediction));
            PersistentEffectsChanged?.Invoke();
        }

        public void CollectGamblesForRoll(int playerId, List<GambleState> results)
        {
            results.Clear();
            for (int i = _gambles.Count - 1; i >= 0; i--)
            {
                if (_gambles[i].TargetPlayerId != playerId)
                    continue;

                results.Add(_gambles[i]);
                _gambles.RemoveAt(i);
            }

            results.Reverse();
            if (results.Count > 0)
                PersistentEffectsChanged?.Invoke();
        }

        public void CollectPersistentEffects(List<PersistentCardEffectState> results)
        {
            foreach (var pair in _cantGoByCaster)
                results.Add(new PersistentCardEffectState
                {
                    Kind = PersistentCardEffectKind.CantGo,
                    PlayerId = pair.Key,
                    TargetPlayerId = pair.Value.TargetPlayerId,
                    RemainingTurns = pair.Value.SkipsRemaining,
                });
            foreach (GambleState gamble in _gambles)
                results.Add(new PersistentCardEffectState
                {
                    Kind = PersistentCardEffectKind.Gamble,
                    PlayerId = gamble.OwnerPlayerId,
                    TargetPlayerId = gamble.TargetPlayerId,
                    Prediction = gamble.Prediction,
                });
        }

        public void Clear()
        {
            _cantGoByCaster.Clear();
            _gambles.Clear();
            PersistentEffectsChanged?.Invoke();
        }
    }
}
