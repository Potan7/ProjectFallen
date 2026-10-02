using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using Runtime.Game.Presentation;
using Cysharp.Threading.Tasks;

namespace Runtime.Game.Board
{
    public sealed class BoardSlotResolver
    {
        private readonly IBoardService _board;
        private readonly IPlayerMovementService _movement;
        private readonly ICardService _cards;
        private readonly NetworkPlayerRegistry _players;
        private readonly MovementPresentationCoordinator _presentations;

        public BoardSlotResolver(
            IBoardService board,
            IPlayerMovementService movement,
            ICardService cards,
            NetworkPlayerRegistry players,
            MovementPresentationCoordinator presentations)
        {
            _board = board;
            _movement = movement;
            _cards = cards;
            _players = players;
            _presentations = presentations;
        }

        public async UniTask ResolveAsync(
            PlayerMovementData movement,
            GameplayResolutionOutput output,
            INetworkGameStateBroadcaster broadcaster,
            int requiredClientCount)
        {
            if (!movement.TriggerBoardSlot)
                return;

            BoardSlotDefinition slot = _board.GetSlot(movement.ToIndex);
            if (slot == null || slot is NormalBoardSlotDefinition)
                return;

            // 안내 카드가 모든 클라이언트에서 타일로 돌아온 뒤 서버 효과를 적용합니다.
            if (broadcaster != null)
            {
                int presentationId = _presentations.BeginNext();
                broadcaster.BroadcastBoardSlotTriggered(
                    presentationId, movement.PlayerId, movement.ToIndex, slot.Description);
                await _presentations.WaitForAllClientsAsync(presentationId, requiredClientCount, default);
            }

            var context = new BoardSlotContext(
                movement.PlayerId,
                _movement,
                _cards,
                _players,
                output);
            slot.Resolve(context);
        }
    }
}
