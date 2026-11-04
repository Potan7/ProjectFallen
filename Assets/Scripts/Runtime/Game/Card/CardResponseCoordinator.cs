using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Board;
using Runtime.Game.Card.ResponseCore;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.UI.GamePlay;
using UnityEngine;

namespace Runtime.Game.Card
{
    /// <summary>
    /// 카드 및 함정 발동 시 열리는 카운터 대응 창(Response Window)과 체인 스택(Response Stack)의 생명주기를 전담하는 코디네이터입니다.
    /// </summary>
    public class CardResponseCoordinator
    {
        private static readonly TimeSpan MinimumResponseTime = TimeSpan.FromSeconds(1);

        public sealed class PendingCardEntry
        {
            public int EntryId;
            public int PlayerId;
            public CardData Card;
            public CardUseSelection Selection;
            public int ResponseTargetEntryId;
            public bool IsTrapTrigger;
        }

        private readonly ICardDatabase _cardDatabase;
        private readonly NetworkPlayerRegistry _playerRegistry;
        private readonly ClientPlayerHandStore _playerHandStore;
        private readonly GameSessionSettings _sessionSettings;
        private readonly GameLogService _gameLogService;
        private readonly IBoardService _boardService;

        private readonly HashSet<int> _noResponseClientIds = new();
        private readonly List<PendingCardEntry> _pendingStack = new();
        private UniTaskCompletionSource<bool> _allResponsesTcs;
        private int _nextEntryId = 1;
        private int _pendingCardPlayId;
        private int _pendingEntryId;
        private int _requiredClientCount;
        private int _expectedResponseCount;
        private double _responseWindowOpenedAt;
        private bool _pendingWaitsForCounter;
        private bool _pendingCounterAccepted;

        public bool HasPendingCardPlay => _pendingCardPlayId > 0;
        public int PendingCardPlayId => _pendingCardPlayId;
        public int PendingEntryId => _pendingEntryId;
        public bool WaitsForCounter => _pendingWaitsForCounter;
        public float RemainingSeconds => (float)ResponseWindowTiming.GetRemainingSeconds(
            _responseWindowOpenedAt, _sessionSettings.GameTime, _sessionSettings.CardResponseTimeout.TotalSeconds);

        public void RebindClient(int oldClientId, int newClientId)
        {
            if (_noResponseClientIds.Remove(oldClientId)) _noResponseClientIds.Add(newClientId);
        }

        public CardResponseCoordinator(
            ICardDatabase cardDatabase,
            NetworkPlayerRegistry playerRegistry,
            ClientPlayerHandStore playerHandStore,
            GameSessionSettings sessionSettings,
            GameLogService gameLogService,
            IBoardService boardService)
        {
            _cardDatabase = cardDatabase;
            _playerRegistry = playerRegistry;
            _playerHandStore = playerHandStore;
            _sessionSettings = sessionSettings;
            _gameLogService = gameLogService;
            _boardService = boardService;
        }

        public int NextEntryId()
        {
            int entryId = _nextEntryId++;
            if (_nextEntryId <= 0)
                _nextEntryId = 1;
            return entryId;
        }

        public PendingCardEntry GetRootEntry()
        {
            return _pendingStack.Count > 0 ? _pendingStack[0] : null;
        }

        public PendingCardEntry GetCurrentEntry()
        {
            return _pendingStack.Count > 0 ? _pendingStack[^1] : null;
        }

        public void BeginPendingCardUse(
            int cardPlayId,
            PendingCardEntry rootEntry,
            int requiredClientCount,
            bool waitsForCounter)
        {
            _pendingCardPlayId = cardPlayId;
            _requiredClientCount = Math.Max(0, requiredClientCount);
            foreach (int id in _playerRegistry.GetSortedPlayerIds())
                if (_playerRegistry.TryGet(id, out NetworkPlayer participant) && participant.IsBot)
                    _requiredClientCount++;
            _pendingStack.Clear();
            _pendingStack.Add(rootEntry);
            BeginResponseWindow(rootEntry.EntryId, waitsForCounter);
        }

        public void BeginResponseWindow(int entryId, bool waitsForCounter)
        {
            _pendingEntryId = entryId;
            _responseWindowOpenedAt = _sessionSettings.GameTime;
            _expectedResponseCount = waitsForCounter ? _requiredClientCount : 0;
            _pendingWaitsForCounter = waitsForCounter;
            _pendingCounterAccepted = false;
            _noResponseClientIds.Clear();
            _allResponsesTcs = waitsForCounter
                ? new UniTaskCompletionSource<bool>()
                : null;

            if (waitsForCounter && _expectedResponseCount == 0)
                _allResponsesTcs.TrySetResult(true);
        }

        public async UniTask WaitForCardResponsesAsync()
        {
            var cancellationToken = _sessionSettings.CancellationToken;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await _sessionSettings.WaitUntilResumedAsync();
                int entryId = _pendingEntryId;
                bool waitsForCounter = _pendingWaitsForCounter;
                UniTaskCompletionSource<bool> responseWindow = _allResponsesTcs;
                double openedAt = _responseWindowOpenedAt;

                if (waitsForCounter)
                {
                    double timeoutSeconds = ResponseWindowTiming.GetRemainingSeconds(
                        openedAt,
                        _sessionSettings.GameTime,
                        _sessionSettings.CardResponseTimeout.TotalSeconds);
                    (bool responseCompleted, _) = await UniTask.WhenAny(
                        responseWindow.Task.AttachExternalCancellation(cancellationToken),
                        _sessionSettings.DelayAsync(timeoutSeconds));
                    await _sessionSettings.WaitUntilResumedAsync();

                    // 완료된 응답 창을 즉시 닫아 타임아웃 직후의 늦은 요청을 거부합니다.
                    if (entryId == _pendingEntryId)
                    {
                        _pendingWaitsForCounter = false;
                        _allResponsesTcs = null;
                        if (!responseCompleted)
                        {
                            Debug.Log(
                                $"[CardResponseCoordinator] Response window {entryId} timed out after " +
                                $"{_sessionSettings.CardResponseTimeout.TotalSeconds:0.##} seconds.");
                        }
                    }
                }

                double minimumSeconds = ResponseWindowTiming.GetRemainingSeconds(
                    openedAt,
                    _sessionSettings.GameTime,
                    MinimumResponseTime.TotalSeconds);
                if (minimumSeconds > 0d)
                {
                    await _sessionSettings.DelayAsync(minimumSeconds);
                }

                // 대기 중 새 카운터가 쌓였다면 새로 열린 응답 창을 이어서 기다립니다.
                if (entryId == _pendingEntryId)
                    return;
            }
        }

        public void ServerRegisterNoResponse(
            int cardPlayId,
            int entryId,
            int clientId)
        {
            if (_sessionSettings.IsPaused || !_pendingWaitsForCounter ||
                cardPlayId != _pendingCardPlayId ||
                entryId != _pendingEntryId ||
                !_noResponseClientIds.Add(clientId))
            {
                return;
            }

            if (_noResponseClientIds.Count >= _expectedResponseCount)
                _allResponsesTcs?.TrySetResult(true);
        }

        public void RegisterServerKnownNoResponses()
        {
            PendingCardEntry currentEntry = GetCurrentEntry();
            PendingCardEntry rootEntry = GetRootEntry();
            if (currentEntry == null || rootEntry == null)
                return;

            var allClientIds = new HashSet<int>();
            var clientsWithCounter = new HashSet<int>();
            IReadOnlyList<CardData> counterCards =
                _cardDatabase.GetCardAllCardsByType(CardType.Counter);

            List<int> playerIds = _playerRegistry.GetSortedPlayerIds();
            for (int playerIndex = 0; playerIndex < playerIds.Count; playerIndex++)
            {
                int playerId = playerIds[playerIndex];
                if (!_playerRegistry.TryGet(playerId, out NetworkPlayer player) ||
                    (!player.IsBot && !player.Owner.IsValid))
                {
                    continue;
                }

                int clientId = player.ResponseParticipantId;
                allClientIds.Add(clientId);
                if (playerId == currentEntry.PlayerId || counterCards == null)
                    continue;

                for (int cardIndex = 0; cardIndex < counterCards.Count; cardIndex++)
                {
                    CardData counterCard = counterCards[cardIndex];
                    if (player.ServerHasCard(counterCard.namespaceId) &&
                        CardResponseRules.CanRespond(
                            counterCard,
                            CreateResponseContext(playerId),
                            currentEntry.Card.concealUseAnnouncement,
                            rootEntry.Card.concealUseAnnouncement))
                    {
                        clientsWithCounter.Add(clientId);
                        break;
                    }
                }
            }

            // 손패 판정은 서버에서도 수행해 클라이언트 누락이나 변조가 진행을 막지 않게 합니다.
            foreach (int clientId in allClientIds)
            {
                if (!clientsWithCounter.Contains(clientId))
                {
                    ServerRegisterNoResponse(
                        _pendingCardPlayId,
                        _pendingEntryId,
                        clientId);
                }
            }
        }

        public bool ServerTryUseCounterCard(
            NetworkPlayer responder,
            int handCardInstanceId,
            int cardPlayId,
            int entryId,
            CardUseSelection counterSelection,
            INetworkGameStateBroadcaster gameStateBroadcaster)
        {
            PendingCardEntry currentEntry = GetCurrentEntry();
            PendingCardEntry rootEntry = GetRootEntry();
            if (responder == null ||
                currentEntry == null ||
                rootEntry == null ||
                !_pendingWaitsForCounter ||
                _pendingCounterAccepted ||
                cardPlayId != _pendingCardPlayId ||
                entryId != _pendingEntryId ||
                responder.PlayerId == currentEntry.PlayerId ||
                (!responder.IsBot && !responder.Owner.IsValid) ||
                _noResponseClientIds.Contains(responder.ResponseParticipantId) ||
                !responder.ServerTryGetHandCard(handCardInstanceId, out HandCard handCard) ||
                !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData counterCard))
            {
                return false;
            }

            CardResponseContext eligibilityContext =
                CreateResponseContext(responder.PlayerId);
            if (!CardResponseRules.CanRespond(
                    counterCard,
                    eligibilityContext,
                    currentEntry.Card.concealUseAnnouncement,
                    rootEntry.Card.concealUseAnnouncement) ||
                !IsSelectionValid(responder.PlayerId, counterSelection, counterCard) ||
                !_cardDatabase.TryGetNetworkCardId(
                    handCard.NamespaceId,
                    out ulong networkCardId) ||
                !_cardDatabase.TryGetNetworkCardId(
                    rootEntry.Card.namespaceId,
                    out ulong rootNetworkCardId))
            {
                return false;
            }

            // 현재 응답 창의 첫 요청만 새 스택 항목으로 승격합니다.
            _pendingCounterAccepted = true;
            if (!responder.ServerTryRemoveCardByInstanceId(
                    handCardInstanceId,
                    out string removedNamespaceId) ||
                !string.Equals(
                    removedNamespaceId,
                    handCard.NamespaceId,
                    StringComparison.Ordinal))
            {
                _pendingCounterAccepted = false;
                return false;
            }

            UniTaskCompletionSource<bool> previousWindow = _allResponsesTcs;
            var counterEntry = new PendingCardEntry
            {
                EntryId = NextEntryId(),
                PlayerId = responder.PlayerId,
                Card = counterCard,
                Selection = counterSelection,
                ResponseTargetEntryId = CardResponseRules.GetResponseTargetEntryId(
                    counterCard,
                    eligibilityContext),
            };
            _pendingStack.Add(counterEntry);
            _gameLogService.AddCounter(
                cardPlayId,
                counterEntry.EntryId,
                counterEntry.PlayerId,
                counterEntry.Card,
                counterEntry.Selection,
                counterEntry.ResponseTargetEntryId);
            bool announcementConcealed = counterCard.concealUseAnnouncement;
            bool waitsForCounter = !counterCard.skipCounterResponse;
            BeginResponseWindow(counterEntry.EntryId, waitsForCounter);
            if (waitsForCounter)
                RegisterServerKnownNoResponses();

            PendingCardEntry root = GetRootEntry();
            bool rootAnnouncementConcealed = root.Card.concealUseAnnouncement &&
                                             !root.IsTrapTrigger;
            CardResponseResolution projected = ResolveResponseStack();
            gameStateBroadcaster.BroadcastCardUseStarted(
                cardPlayId,
                counterEntry.EntryId,
                responder.PlayerId,
                networkCardId,
                announcementConcealed,
                waitsForCounter,
                counterSelection,
                root.EntryId,
                root.PlayerId,
                rootNetworkCardId,
                rootAnnouncementConcealed,
                projected.GetSelection(root.EntryId),
                root.IsTrapTrigger,
                (float)_sessionSettings.CardResponseTimeout.TotalSeconds);
            previousWindow?.TrySetResult(false);
            return true;
        }

        public bool ClientCanUseCounter(
            int handCardInstanceId,
            int responderPlayerId,
            in CardUseAnnouncement announcement)
        {
            if (!_playerHandStore.TryGetHand(responderPlayerId, out var hand))
                return false;

            for (int i = 0; i < hand.Count; i++)
            {
                HandCard handCard = hand[i];
                if (handCard.InstanceId != handCardInstanceId ||
                    !_cardDatabase.TryGetCardData(handCard.NamespaceId, out CardData counterCard))
                {
                    continue;
                }

                CardData currentCard = null;
                CardData rootCard = null;
                if ((!string.IsNullOrEmpty(announcement.NamespaceId) &&
                     !_cardDatabase.TryGetCardData(
                         announcement.NamespaceId,
                         out currentCard)) ||
                    (!string.IsNullOrEmpty(announcement.RootNamespaceId) &&
                     !_cardDatabase.TryGetCardData(
                         announcement.RootNamespaceId,
                         out rootCard)))
                {
                    continue;
                }

                return CardResponseRules.CanRespond(
                    counterCard,
                    new CardResponseContext(
                        responderPlayerId,
                        announcement.EntryId,
                        announcement.PlayerId,
                        currentCard,
                        announcement.Selection,
                        announcement.RootEntryId,
                        announcement.RootPlayerId,
                        rootCard,
                        announcement.RootSelection,
                        rootIsTrapTrigger: announcement.RootIsTrapTrigger),
                    announcement.IsConcealed,
                    announcement.RootIsConcealed);
            }

            return false;
        }

        public CardResponseResolution ResolveResponseStack()
        {
            PendingCardEntry root = GetRootEntry();
            return CardResponseStackResolver.Resolve(
                _pendingStack,
                new CardResponseResolution(),
                counter => counter.EntryId,
                counter => counter.Selection,
                (counter, resolution) =>
                {
                    var context = new CardResponseContext(
                        counter.PlayerId,
                        counter.EntryId,
                        counter.PlayerId,
                        counter.Card,
                        resolution.GetSelection(counter.EntryId),
                        root.EntryId,
                        root.PlayerId,
                        root.Card,
                        resolution.GetSelection(root.EntryId),
                        counter.ResponseTargetEntryId,
                        counter.Selection,
                        root.IsTrapTrigger);
                    CardResponseRules.Apply(counter.Card, context, resolution);
                });
        }

        public bool TryFindRootCanceller(
            int rootEntryId,
            CardResponseResolution resolution,
            out int playerId)
        {
            for (int i = _pendingStack.Count - 1; i > 0; i--)
            {
                PendingCardEntry entry = _pendingStack[i];
                if (entry.ResponseTargetEntryId != rootEntryId ||
                    resolution.IsCancelled(entry.EntryId) ||
                    entry.Card?.responseEffects == null)
                {
                    continue;
                }

                for (int effectIndex = 0;
                     effectIndex < entry.Card.responseEffects.Count;
                     effectIndex++)
                {
                    if (entry.Card.responseEffects[effectIndex] is CancelCardResponseEffect)
                    {
                        playerId = entry.PlayerId;
                        return true;
                    }
                }
            }

            playerId = -1;
            return false;
        }

        public void EndPendingCardUse()
        {
            _pendingCardPlayId = 0;
            _pendingEntryId = 0;
            _requiredClientCount = 0;
            _expectedResponseCount = 0;
            _responseWindowOpenedAt = 0d;
            _pendingWaitsForCounter = false;
            _pendingCounterAccepted = false;
            _pendingStack.Clear();
            _noResponseClientIds.Clear();
            _allResponsesTcs = null;
        }

        public CardResponseContext CreateResponseContext(int responderPlayerId)
        {
            PendingCardEntry current = GetCurrentEntry();
            PendingCardEntry root = GetRootEntry();
            CardResponseResolution projected = ResolveResponseStack();
            return new CardResponseContext(
                responderPlayerId,
                current.EntryId,
                current.PlayerId,
                current.Card,
                projected.GetSelection(current.EntryId),
                root.EntryId,
                root.PlayerId,
                root.Card,
                projected.GetSelection(root.EntryId),
                rootIsTrapTrigger: root.IsTrapTrigger);
        }

        public bool IsSelectionValid(int ownerPlayerId, in CardUseSelection selection, CardData card)
        {
            if (!selection.IsValid || card == null)
                return false;

            CardTargetSelector.CardTargetSelectionMode mode =
                card.targetSelector?.SelectionMode ?? CardTargetSelector.CardTargetSelectionMode.Self;

            if (mode == CardTargetSelector.CardTargetSelectionMode.Self)
                return selection.PlayerId == ownerPlayerId && selection.TileIndex < 0;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectDirection)
                return selection.PlayerId == ownerPlayerId && selection.TileIndex is -1 or 1;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectNumber)
            {
                return selection.PlayerId == ownerPlayerId &&
                       selection.TileIndex is >= 1 and <= 6;
            }

            if (!_playerRegistry.TryGet(selection.PlayerId, out _))
                return false;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectPlayer)
                return selection.TileIndex < 0;

            return selection.TileIndex >= 0 && selection.TileIndex < _boardService.TrackLength;
        }
    }
}
