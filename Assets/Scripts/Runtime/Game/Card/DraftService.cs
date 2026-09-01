using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet.Connection;
using Runtime.Game.Network;
using Runtime.Shared;
using UnityEngine;

namespace Runtime.Game.Card
{
    // 서버가 후보와 선택 상태를 보관하므로 클라이언트는 후보 인덱스만 요청합니다.
    public sealed class DraftService
    {
        private const string HostExcludedCardId = "core:this_game_is_boring";
        private const string CooperationCardId = "core:how_we_work";
        private sealed class PendingDraft
        {
            public int DraftId;
            public readonly List<string> Candidates = new();
            public readonly UniTaskCompletionSource<string> Completion = new();
        }

        private readonly ICardService _cardService;
        private readonly ICardDatabase _cardDatabase;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly PlayerControlRegistry _playerControlRegistry;
        private readonly Dictionary<int, PendingDraft> _pendingByPlayerId = new();
        private int _nextDraftId = 1;

        public DraftService(
            ICardService cardService,
            ICardDatabase cardDatabase,
            NetworkPlayerRegistry playerRegistry,
            PlayerControlRegistry playerControlRegistry)
        {
            _cardService = cardService;
            _cardDatabase = cardDatabase;
            _playerRegistry = playerRegistry;
            _playerControlRegistry = playerControlRegistry;
        }

        public bool IsPlayerDraftPending(int playerId)
        {
            return _pendingByPlayerId.ContainsKey(playerId);
        }

        public async UniTask<string> SelectCardAsync(
            int playerId,
            string poolId,
            int candidateCount)
        {
            if (_pendingByPlayerId.ContainsKey(playerId) ||
                !_playerRegistry.TryGet(playerId, out NetworkPlayer player))
            {
                return null;
            }

            var pending = new PendingDraft
            {
                DraftId = _nextDraftId++,
            };
            bool excludeHostCard =
                _playerRegistry.TryGetHostPlayer(out NetworkPlayer host) &&
                host.PlayerId == playerId;
            bool excludeCooperationCard =
                _playerRegistry.GetSortedPlayerIds().Count < 3;
            int excludedCardCount =
                (excludeHostCard ? 1 : 0) +
                (excludeCooperationCard ? 1 : 0);
            if (!_cardService.TryDrawCards(
                    poolId,
                    candidateCount + excludedCardCount,
                    pending.Candidates))
            {
                return null;
            }

            if (excludeHostCard)
                pending.Candidates.Remove(HostExcludedCardId);

            if (excludeCooperationCard)
                pending.Candidates.Remove(CooperationCardId);

            while (pending.Candidates.Count > candidateCount)
                pending.Candidates.RemoveAt(pending.Candidates.Count - 1);

            if (pending.Candidates.Count != candidateCount)
            {
                Debug.LogError(
                    $"[DraftService] Pool '{poolId}' needs at least " +
                    $"{candidateCount} unique cards. Found: {pending.Candidates.Count}");
                return null;
            }

            if (player.ServerHasAutoDraftPick() &&
                player.ServerConsumeAutoDraftPick())
            {
                string automaticPick = pending.Candidates[
                    Random.Range(0, pending.Candidates.Count)];
                Debug.Log(
                    $"[DraftService] Player {playerId} automatically picked a draft card.");
                return automaticPick;
            }

            var networkCardIds = new ulong[pending.Candidates.Count];
            for (int i = 0; i < pending.Candidates.Count; i++)
            {
                if (!_cardDatabase.TryGetNetworkCardId(
                        pending.Candidates[i],
                        out networkCardIds[i]))
                {
                    Debug.LogError(
                        $"[DraftService] Network ID not found: {pending.Candidates[i]}");
                    return null;
                }
            }

            _pendingByPlayerId.Add(playerId, pending);
            player.TargetShowDraft(
                player.Owner,
                pending.DraftId,
                networkCardIds);
            return await pending.Completion.Task;
        }

        public bool TrySelect(
            NetworkConnection caller,
            int playerId,
            int draftId,
            int optionIndex)
        {
            if (!_playerControlRegistry.CanControl(caller, playerId) ||
                !_pendingByPlayerId.TryGetValue(playerId, out PendingDraft pending) ||
                pending.DraftId != draftId ||
                optionIndex < 0 ||
                optionIndex >= pending.Candidates.Count)
            {
                return false;
            }

            string selectedNamespaceId = pending.Candidates[optionIndex];
            _pendingByPlayerId.Remove(playerId);

            if (_playerRegistry.TryGet(playerId, out NetworkPlayer player))
                player.TargetCompleteDraft(player.Owner, draftId);

            pending.Completion.TrySetResult(selectedNamespaceId);
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void ServerDebugCancelAll()
        {
            foreach (KeyValuePair<int, PendingDraft> pair in _pendingByPlayerId)
            {
                if (_playerRegistry.TryGet(pair.Key, out NetworkPlayer player))
                {
                    player.TargetCompleteDraft(
                        player.Owner,
                        pair.Value.DraftId);
                }

                pair.Value.Completion.TrySetResult(null);
            }

            _pendingByPlayerId.Clear();
        }
#endif
    }
}
