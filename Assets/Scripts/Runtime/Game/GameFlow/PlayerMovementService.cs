using System.Collections.Generic;
using Runtime.Game.Board;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.GameFlow
{
    public sealed class PlayerMovementService : IPlayerMovementService
    {
        private readonly IBoardService _boardService;
        private readonly NetworkPlayerRegistry _players;
        private readonly PlayerStatisticsService _statistics;
        private readonly MovementRangeEffectService _rangeEffects;
        private readonly Card.Phase5CardStateService _phase5State;

        public PlayerMovementService(
            IBoardService boardService,
            NetworkPlayerRegistry players,
            PlayerStatisticsService statistics,
            MovementRangeEffectService rangeEffects,
            Card.Phase5CardStateService phase5State)
        {
            _boardService = boardService;
            _players = players;
            _statistics = statistics;
            _rangeEffects = rangeEffects;
            _phase5State = phase5State;
        }

        public bool TryMoveBy(int playerId, int amount, MovementType moveType, out PlayerMovementData movement)
        {
            movement = default;
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return false;

            int destination = _boardService.CalculateMovedPosition(player.CurrentPosition.Value, amount);
            return TryMove(player, destination, moveType, out movement);
        }

        public bool TryMoveTo(int playerId, int destination, MovementType moveType, out PlayerMovementData movement)
        {
            movement = default;
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return false;

            int clampedDestination = _boardService.CalculateMovedPosition(0, destination);
            return TryMove(player, clampedDestination, moveType, out movement);
        }

        private bool TryMove(
            NetworkPlayer player,
            int destination,
            MovementType moveType,
            out PlayerMovementData movement)
        {
            int currentPosition = player.CurrentPosition.Value;
            MovementPathStep[] path = _rangeEffects.BuildBlockedPath(
                player.PlayerId, currentPosition, destination, moveType, _players, out destination);
            movement = new PlayerMovementData
            {
                PlayerId = player.PlayerId,
                FromIndex = currentPosition,
                ToIndex = destination,
                MoveType = moveType,
                Path = path,
                SkipArrival = currentPosition == destination,
            };

            if (currentPosition == destination && path == null)
                return false;

            List<NetworkPlayer> followers = null;
            if (currentPosition != destination)
            {
                List<int> playerIds = _players.GetSortedPlayerIds();
                for (int i = 0; i < playerIds.Count; i++)
                {
                    if (playerIds[i] != player.PlayerId &&
                        _players.TryGet(playerIds[i], out NetworkPlayer candidate) &&
                        _rangeEffects.TryGetFollowerDestination(
                            player.PlayerId,
                            currentPosition,
                            destination,
                            candidate.CurrentPosition.Value, out _))
                    {
                        (followers ??= new List<NetworkPlayer>()).Add(candidate);
                    }
                }
            }

            player.ServerSetPosition(destination);
            if (currentPosition != destination) _phase5State.ProcessArrival(player.PlayerId, destination);
            _statistics.RecordMovement(player.PlayerId, currentPosition, destination);

            if (followers != null)
            {
                var additional = new List<PlayerMovementData>(followers.Count);
                for (int i = 0; i < followers.Count; i++)
                {
                    NetworkPlayer follower = followers[i];
                    int from = follower.CurrentPosition.Value;
                    _rangeEffects.TryGetFollowerDestination(
                        player.PlayerId,
                        currentPosition,
                        destination,
                        from, out int to);
                    to = _boardService.CalculateMovedPosition(0, to);
                    if (from == to)
                        continue;

                    follower.ServerSetPosition(to);
                    _phase5State.ProcessArrival(follower.PlayerId, to);
                    _statistics.RecordMovement(follower.PlayerId, from, to);
                    additional.Add(new PlayerMovementData
                    {
                        PlayerId = follower.PlayerId,
                        FromIndex = from,
                        ToIndex = to,
                        MoveType = MovementType.Slide,
                    });
                }

                movement.AdditionalMovements = additional.ToArray();
            }

            return true;
        }
    }
}
