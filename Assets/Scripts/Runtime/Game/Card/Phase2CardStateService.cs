using System.Collections.Generic;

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

        public void ArmCantGo(int casterPlayerId, int targetPlayerId)
        {
            _cantGoByCaster[casterPlayerId] = new CantGoState
            {
                TargetPlayerId = targetPlayerId,
                SkipsRemaining = 2,
            };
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
                return CantGoTurnResult.Skip;
            }

            _cantGoByCaster.Remove(playerId);
            return CantGoTurnResult.Activate;
        }

        public void ArmGamble(int ownerPlayerId, int targetPlayerId, int prediction)
        {
            _gambles.Add(new GambleState(ownerPlayerId, targetPlayerId, prediction));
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
        }

        public void Clear()
        {
            _cantGoByCaster.Clear();
            _gambles.Clear();
        }
    }
}
