using System.Collections.Generic;
using Runtime.Game.Board;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using Runtime.Game.Card;

namespace Runtime.Game.GameFlow
{
    public sealed class PlayerMovementService : IPlayerMovementService
    {
        private readonly IBoardService _boardService;
        private readonly NetworkPlayerRegistry _players;
        private readonly PlayerStatisticsService _statistics;
        private readonly Phase3CardStateService _phase3State;

        public PlayerMovementService(
            IBoardService boardService,
            NetworkPlayerRegistry players,
            PlayerStatisticsService statistics,
            Phase3CardStateService phase3State)
        {
            _boardService = boardService;
            _players = players;
            _statistics = statistics;
            _phase3State = phase3State;
        }

        public bool TryMoveBy(int playerId, int amount, MovementType moveType, out PlayerMovementData movement)
        {
            movement = default;
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return false;

            int destination = _boardService.CalculateMovedPosition(player.CurrentPosition.Value, amount);
            destination = _phase3State.ClampDestination(
                playerId,
                player.CurrentPosition.Value,
                destination,
                _players);
            return TryMove(player, destination, moveType, out movement);
        }

        public bool TryMoveTo(int playerId, int destination, MovementType moveType, out PlayerMovementData movement)
        {
            movement = default;
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return false;

            int clampedDestination = _boardService.CalculateMovedPosition(0, destination);
            clampedDestination = _phase3State.ClampDestination(
                playerId,
                player.CurrentPosition.Value,
                clampedDestination,
                _players);
            return TryMove(player, clampedDestination, moveType, out movement);
        }

        private bool TryMove(
            NetworkPlayer player,
            int destination,
            MovementType moveType,
            out PlayerMovementData movement)
        {
            int currentPosition = player.CurrentPosition.Value;
            movement = new PlayerMovementData
            {
                PlayerId = player.PlayerId,
                FromIndex = currentPosition,
                ToIndex = destination,
                MoveType = moveType
            };

            if (currentPosition == destination)
                return false;

            List<NetworkPlayer> followers = null;
            if (_phase3State.IsPopstarCaster(player.PlayerId))
            {
                List<int> playerIds = _players.GetSortedPlayerIds();
                for (int i = 0; i < playerIds.Count; i++)
                {
                    if (playerIds[i] != player.PlayerId &&
                        _players.TryGet(playerIds[i], out NetworkPlayer candidate) &&
                        _phase3State.IsInsidePopstarRadius(
                            currentPosition,
                            candidate.CurrentPosition.Value))
                    {
                        (followers ??= new List<NetworkPlayer>()).Add(candidate);
                    }
                }
            }

            player.ServerSetPosition(destination);
            _statistics.RecordMovement(player.PlayerId, currentPosition, destination);

            if (followers != null)
            {
                var additional = new List<PlayerMovementData>(followers.Count);
                for (int i = 0; i < followers.Count; i++)
                {
                    NetworkPlayer follower = followers[i];
                    int from = follower.CurrentPosition.Value;
                    int to = _phase3State.GetPopstarFollowerDestination(
                        currentPosition,
                        destination,
                        from);
                    to = _boardService.CalculateMovedPosition(0, to);
                    if (from == to)
                        continue;

                    follower.ServerSetPosition(to);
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
