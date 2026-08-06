using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using Runtime.Game.Network;

namespace Runtime.Game.GameFlow
{
    public class TurnStartService
    {
        private const int TurnDraftCandidateCount = 3;

        private readonly DraftService _draftService;
        private readonly NetworkPlayerRegistry _players;

        public TurnStartService(
            DraftService draftService,
            NetworkPlayerRegistry players)
        {
            _draftService = draftService;
            _players = players;
        }

        public async UniTask HandleTurnStartedAsync(int playerId)
        {
            if (!_players.TryGet(playerId, out NetworkPlayer player))
                return;

            string namespaceId = await _draftService.SelectCardAsync(
                playerId,
                CardPoolIds.TurnDraft,
                TurnDraftCandidateCount);
            if (!string.IsNullOrWhiteSpace(namespaceId))
                player.ServerAddCard(namespaceId);
        }
    }
}
