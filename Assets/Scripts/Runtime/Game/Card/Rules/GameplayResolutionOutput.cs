using System.Collections.Generic;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    public class GameplayResolutionOutput
    {
        private readonly List<PlayerMovementData> _movements = new();
        private readonly List<ArmedTrapInstance> _armedTraps = new();
        private readonly List<ArmedTrapInstance> _consumedTraps = new();
        private readonly List<string> _gameLogs = new();
        private readonly List<CardDiscardedTriggerPayload> _discardEvents = new();

        public IReadOnlyList<PlayerMovementData> Movements => _movements;
        public IReadOnlyList<ArmedTrapInstance> ArmedTraps => _armedTraps;
        public IReadOnlyList<ArmedTrapInstance> ConsumedTraps => _consumedTraps;
        public IReadOnlyList<string> GameLogs => _gameLogs;
        public IReadOnlyList<CardDiscardedTriggerPayload> DiscardEvents => _discardEvents;

        public void AddMovement(in PlayerMovementData movement)
        {
            PlayerMovementData primary = movement;
            PlayerMovementData[] additional = primary.AdditionalMovements;
            primary.AdditionalMovements = null;
            if (additional != null && additional.Length > 0)
            {
                primary.FollowingMovements = new FollowingMovementData[additional.Length];
                for (int i = 0; i < additional.Length; i++)
                    primary.FollowingMovements[i] = new FollowingMovementData
                    {
                        PlayerId = additional[i].PlayerId,
                        FromIndex = additional[i].FromIndex,
                        ToIndex = additional[i].ToIndex,
                    };
            }
            _movements.Add(primary);

            for (int i = 0; i < (additional?.Length ?? 0); i++)
            {
                PlayerMovementData follower = additional[i];
                follower.AdditionalMovements = null;
                follower.SkipPresentation = true;
                _movements.Add(follower);
            }
        }

        public void AddArmedTrap(ArmedTrapInstance trap)
        {
            if (trap != null)
                _armedTraps.Add(trap);
        }

        public void AddConsumedTrap(ArmedTrapInstance trap)
        {
            if (trap != null)
                _consumedTraps.Add(trap);
        }

        public void AddGameLog(string message)
        {
            if (!string.IsNullOrWhiteSpace(message))
                _gameLogs.Add(message);
        }

        public void AddDiscardEvent(int playerId, int count)
        {
            if (count > 0)
                _discardEvents.Add(new CardDiscardedTriggerPayload(playerId, count));
        }
    }
}
