using System.Collections.Generic;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.GameFlow;
using Runtime.Game.Serialization;
using Runtime.Game.UI.GamePlay;
using Runtime.Shared;

namespace Runtime.Game.Network
{
    public sealed class NetworkGameStateBridge
    {
        private readonly GameUIState _gameUIState;
        private readonly LocalPlayerContext _localPlayerContext;
        private readonly ClientPlayerHandStore _playerHandStore;
        private readonly ICardDatabase _cardDatabase;
        private readonly BoardGeneratorView _boardGeneratorView;
        private readonly NetworkSession _networkSession;
        private readonly List<HandCard> _decodedHand = new();

        public NetworkGameStateBridge(
            GameUIState gameUIState,
            LocalPlayerContext localPlayerContext,
            ClientPlayerHandStore playerHandStore,
            ICardDatabase cardDatabase,
            BoardGeneratorView boardGeneratorView,
            NetworkSession networkSession)
        {
            _gameUIState = gameUIState;
            _localPlayerContext = localPlayerContext;
            _playerHandStore = playerHandStore;
            _cardDatabase = cardDatabase;
            _boardGeneratorView = boardGeneratorView;
            _networkSession = networkSession;
        }

        public void ApplyCurrentTurnPlayer(int playerId)
        {
            _gameUIState.CurrentTurnPlayerId.Value = playerId;
            _gameUIState.ActionCardLimitReached.Value = false;
            _localPlayerContext.ApplyCurrentTurn(playerId);
        }

        public void ApplyPersistentEffects(PersistentCardEffectState[] effects)
        {
            _gameUIState.PersistentEffects.Clear();
            if (effects != null)
                _gameUIState.PersistentEffects.AddRange(effects);
            _gameUIState.OnPersistentEffectsChanged.OnNext(R3.Unit.Default);
        }

        public void ApplyActionCardLimitReached(bool reached)
        {
            _gameUIState.ActionCardLimitReached.Value = reached;
        }

        public void ApplyLastDiceResult(int diceResult)
        {
            _gameUIState.LastDiceResult.Value = diceResult;
        }

        public void ApplyTurnPhase(Runtime.Game.GameFlow.GameTurnPhase phase)
        {
            _gameUIState.TurnPhase.Value = phase;
        }

        public void ApplyCardChainResolved(int cardPlayId, string summary, string result)
        {
            ApplyGameLog(summary);
            _gameUIState.OnCardChainResolved.OnNext((cardPlayId, result));
        }

        public void ApplyVictory(
            int winnerPlayerId,
            PlayerStatisticsData[] statistics)
        {
            _gameUIState.PlayerStatistics.Clear();
            for (int i = 0; i < statistics.Length; i++)
                ApplyPlayerStatistics(statistics[i]);

            _gameUIState.WinnerPlayerId.Value = winnerPlayerId;
        }

        public void ApplyPlayerStatistics(PlayerStatisticsData statistics)
        {
            _gameUIState.PlayerStatistics[statistics.PlayerId] = statistics;
        }

        public bool ApplyCardUseStarted(
            int cardPlayId,
            int entryId,
            int sourcePlayerId,
            ulong networkCardId,
            bool isAnnouncementConcealed,
            bool waitsForCounter,
            CardUseSelection selection,
            int rootEntryId,
            int rootPlayerId,
            ulong rootNetworkCardId,
            bool isRootAnnouncementConcealed,
            CardUseSelection rootSelection,
            bool rootIsTrapTrigger,
            float responseTimeoutSeconds,
            int localClientId)
        {
            string namespaceId = string.Empty;
            string rootNamespaceId = string.Empty;
            CardData sourceCard = null;
            CardData rootCard = null;
            bool sourceIdentityVisible = networkCardId != 0UL;
            bool rootIdentityVisible = rootNetworkCardId != 0UL;

            if (sourceIdentityVisible &&
                !_cardDatabase.TryGetNamespaceId(networkCardId, out namespaceId))
            {
                UnityEngine.Debug.LogError(
                    $"[NetworkGameStateBridge] Unknown announced card ID: {networkCardId:X16}.");
                return false;
            }

            if ((sourceIdentityVisible &&
                 !_cardDatabase.TryGetCardData(namespaceId, out sourceCard)) ||
                (rootIdentityVisible &&
                 (!_cardDatabase.TryGetNamespaceId(
                      rootNetworkCardId,
                      out rootNamespaceId) ||
                  !_cardDatabase.TryGetCardData(rootNamespaceId, out rootCard))))
            {
                return false;
            }

            bool canLocalRespond = waitsForCounter &&
                                   TrySelectCounterPlayer(
                                       localClientId,
                                       entryId,
                                       sourcePlayerId,
                                       sourceCard,
                                       selection,
                                       rootEntryId,
                                       rootPlayerId,
                                       rootCard,
                                       rootSelection,
                                       rootIsTrapTrigger,
                                       isAnnouncementConcealed,
                                       isRootAnnouncementConcealed);
            var announcement = new CardUseAnnouncement(
                cardPlayId,
                entryId,
                sourcePlayerId,
                namespaceId,
                isAnnouncementConcealed,
                waitsForCounter,
                selection,
                canLocalRespond,
                rootEntryId,
                rootPlayerId,
                rootNamespaceId,
                isRootAnnouncementConcealed,
                rootSelection,
                rootIsTrapTrigger,
                responseTimeoutSeconds);
            _gameUIState.PendingCardUse = waitsForCounter ? announcement : null;
            _gameUIState.OnCardUseAnnounced.OnNext(announcement);

            return canLocalRespond;
        }

        public void ApplyCardUseResolved(int cardPlayId)
        {
            if (_gameUIState.PendingCardUse is { } pending &&
                pending.CardPlayId == cardPlayId)
            {
                _gameUIState.PendingCardUse = null;
                // 핫시트에서 잠시 대응 플레이어로 바뀐 화면을 현재 턴 플레이어로 복구합니다.
                _localPlayerContext.ApplyCurrentTurn(
                    _gameUIState.CurrentTurnPlayerId.CurrentValue);
            }

            _gameUIState.OnCardUseResolved.OnNext(cardPlayId);
        }

        public void ApplyGameLog(string message)
        {
            if (!string.IsNullOrWhiteSpace(message))
                _gameUIState.OnGameLogAdded.OnNext(_networkSession.FormatBotReferences(message));
        }

        public void ApplyBoardSlotTriggered(int presentationId, int playerId, int tileIndex, string description)
        {
            _gameUIState.OnBoardSlotTriggered.OnNext(
                new BoardSlotAnnouncement(presentationId, playerId, tileIndex, description, _networkSession.GetPlayerLabel(playerId)));
            ApplyGameLog($"[타일 효과] P{playerId + 1}의 {tileIndex + 1}번 칸: {description}");
        }

        public void ApplyEmote(int playerId)
        {
            _gameUIState.OnEmoteShown.OnNext(playerId);
        }

        public void ApplyToiletGhostTriggered(int ownerPlayerId)
        {
            _gameUIState.OnToiletGhostTriggered.OnNext(ownerPlayerId);
        }

        private bool TrySelectCounterPlayer(
            int localClientId,
            int currentEntryId,
            int sourcePlayerId,
            CardData sourceCard,
            CardUseSelection selection,
            int rootEntryId,
            int rootPlayerId,
            CardData rootCard,
            CardUseSelection rootSelection,
            bool rootIsTrapTrigger,
            bool currentCardConcealed,
            bool rootCardConcealed)
        {
            PlayerInfo[] playerInfos = _networkSession.PlayerInfos;
            if (playerInfos == null)
                return false;

            for (int playerIndex = 0; playerIndex < playerInfos.Length; playerIndex++)
            {
                PlayerInfo playerInfo = playerInfos[playerIndex];
                if (playerInfo.ControllerClientId != localClientId ||
                    playerInfo.PlayerId == sourcePlayerId ||
                    !_playerHandStore.TryGetHand(
                        playerInfo.PlayerId,
                        out IReadOnlyList<HandCard> hand))
                {
                    continue;
                }

                for (int cardIndex = 0; cardIndex < hand.Count; cardIndex++)
                {
                    if (_cardDatabase.TryGetCardData(
                            hand[cardIndex].NamespaceId,
                            out CardData card) &&
                        CardResponseRules.CanRespond(
                            card,
                            new CardResponseContext(
                                playerInfo.PlayerId,
                                currentEntryId,
                                sourcePlayerId,
                                sourceCard,
                                selection,
                                rootEntryId,
                                rootPlayerId,
                                rootCard,
                                rootSelection,
                                rootIsTrapTrigger: rootIsTrapTrigger),
                            currentCardConcealed,
                            rootCardConcealed))
                    {
                        _localPlayerContext.TrySelectControlledPlayer(playerInfo.PlayerId);
                        return true;
                    }
                }
            }

            return false;
        }

        public void ApplyPlayerPosition(int playerId, int position)
        {
            if (_gameUIState.PlayerPositions.TryGetValue(
                    playerId,
                    out int currentPosition) &&
                currentPosition == position)
            {
                return;
            }

            // 호스트에서 서버/클라이언트 콜백이 모두 들어와도 한 번만 UI 변경을 발행합니다.
            _gameUIState.PlayerPositions[playerId] = position;
        }

        public void ApplyNetworkPlayerHand(
            int playerId,
            NetworkHandCard[] networkHandCards,
            int transferPlayerId = -1)
        {
            _decodedHand.Clear();
            for (int i = 0; i < networkHandCards.Length; i++)
            {
                NetworkHandCard networkCard = networkHandCards[i];
                if (!_cardDatabase.TryGetNamespaceId(
                        networkCard.CardHash,
                        out string namespaceId))
                {
                    UnityEngine.Debug.LogError(
                        $"[NetworkGameStateBridge] Unknown network card ID: " +
                        $"{networkCard.CardHash:X16}.");
                    continue;
                }

                _decodedHand.Add(new HandCard(networkCard.InstanceId, namespaceId));
            }

            // 네트워크 해시는 수신 경계에서 바로 Namespace ID로 복원한다.
            _playerHandStore.UpdateHand(playerId, _decodedHand, transferPlayerId);
        }

        public void ApplyDraftStarted(
            int playerId,
            int draftId,
            ulong[] candidateCardIds)
        {
            var namespaceIds = new string[candidateCardIds.Length];
            for (int i = 0; i < candidateCardIds.Length; i++)
            {
                if (!_cardDatabase.TryGetNamespaceId(
                        candidateCardIds[i],
                        out namespaceIds[i]))
                {
                    UnityEngine.Debug.LogError(
                        $"[NetworkGameStateBridge] Unknown draft card ID: " +
                        $"{candidateCardIds[i]:X16}.");
                    return;
                }
            }

            // 핫시트에서는 드래프트 대상의 손패와 입력으로 즉시 전환합니다.
            _localPlayerContext.TrySelectControlledPlayer(playerId);
            var offer = new DraftOffer(draftId, playerId, namespaceIds);
            _gameUIState.PendingDraft = offer;
            _gameUIState.OnDraftStarted.OnNext(offer);
        }

        public void ApplyDraftCompleted(int draftId)
        {
            if (_gameUIState.PendingDraft is not { } pending ||
                pending.DraftId != draftId)
            {
                return;
            }

            _gameUIState.PendingDraft = null;
            _localPlayerContext.ApplyCurrentTurn(
                _gameUIState.CurrentTurnPlayerId.CurrentValue);
            _gameUIState.OnDraftCompleted.OnNext(draftId);
        }

        public void ApplyTrapIndicator(
            int linePlayerId,
            int tileIndex,
            bool visible,
            bool isSecret)
        {
            PlayerBoardInfo boardInfo = _boardGeneratorView.GetPlayerBoardInfo(linePlayerId);
            if (boardInfo.IsEmpty || tileIndex < 0 || tileIndex >= boardInfo.TileSpan.Length)
            {
                UnityEngine.Debug.LogWarning(
                    $"[NetworkGameStateBridge] Trap tile not found. PlayerId: {linePlayerId}, TileIndex: {tileIndex}.");
                return;
            }

            // RPC 수신 범위에 맞는 공개 또는 비공개 함정 개수만 갱신합니다.
            boardInfo.TileSpan[tileIndex].SetTrapIndicatorVisible(visible, isSecret);
        }

        public void ApplyTrapCardUpsert(
            int instanceId,
            int ownerPlayerId,
            string cardNamespaceId,
            bool isBoardTrap,
            int linePlayerId,
            int tileIndex)
        {
            var trap = new TrapCardDisplayData(
                instanceId,
                ownerPlayerId,
                cardNamespaceId);

            if (isBoardTrap)
            {
                if (TryGetTile(linePlayerId, tileIndex, out TileObject tile))
                    tile.UpsertTrapCard(trap);
                return;
            }

            if (!_gameUIState.ProfileTraps.TryGetValue(
                    ownerPlayerId,
                    out List<TrapCardDisplayData> traps))
            {
                traps = new List<TrapCardDisplayData>();
                _gameUIState.ProfileTraps.Add(ownerPlayerId, traps);
            }

            for (int i = 0; i < traps.Count; i++)
            {
                if (traps[i].InstanceId != instanceId)
                    continue;

                if (!string.IsNullOrWhiteSpace(cardNamespaceId) ||
                    string.IsNullOrWhiteSpace(traps[i].CardNamespaceId))
                {
                    traps[i] = trap;
                    _gameUIState.OnProfileTrapsChanged.OnNext(ownerPlayerId);
                }
                return;
            }

            traps.Add(trap);
            _gameUIState.OnProfileTrapsChanged.OnNext(ownerPlayerId);
        }

        public void ApplyTrapCardRemoval(
            int instanceId,
            int ownerPlayerId,
            bool isBoardTrap,
            int linePlayerId,
            int tileIndex)
        {
            if (isBoardTrap)
            {
                if (TryGetTile(linePlayerId, tileIndex, out TileObject tile))
                    tile.RemoveTrapCard(instanceId);
                return;
            }

            if (!_gameUIState.ProfileTraps.TryGetValue(
                    ownerPlayerId,
                    out List<TrapCardDisplayData> traps))
            {
                return;
            }

            for (int i = 0; i < traps.Count; i++)
            {
                if (traps[i].InstanceId != instanceId)
                    continue;

                traps.RemoveAt(i);
                _gameUIState.OnProfileTrapsChanged.OnNext(ownerPlayerId);
                return;
            }
        }

        private bool TryGetTile(
            int linePlayerId,
            int tileIndex,
            out TileObject tile)
        {
            PlayerBoardInfo boardInfo = _boardGeneratorView.GetPlayerBoardInfo(linePlayerId);
            if (!boardInfo.IsEmpty &&
                tileIndex >= 0 &&
                tileIndex < boardInfo.TileSpan.Length)
            {
                tile = boardInfo.TileSpan[tileIndex];
                return true;
            }

            UnityEngine.Debug.LogWarning(
                $"[NetworkGameStateBridge] Trap tile not found. PlayerId: {linePlayerId}, TileIndex: {tileIndex}.");
            tile = null;
            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void DebugResetScenarioState()
        {
            var profileTrapOwners = new List<int>(_gameUIState.ProfileTraps.Keys);
            _gameUIState.ProfileTraps.Clear();
            for (int i = 0; i < profileTrapOwners.Count; i++)
                _gameUIState.OnProfileTrapsChanged.OnNext(profileTrapOwners[i]);

            PlayerInfo[] players = _networkSession.PlayerInfos;
            if (players == null)
                return;

            for (int playerIndex = 0; playerIndex < players.Length; playerIndex++)
            {
                PlayerBoardInfo boardInfo =
                    _boardGeneratorView.GetPlayerBoardInfo(players[playerIndex].PlayerId);
                if (boardInfo.IsEmpty)
                    continue;

                for (int tileIndex = 0; tileIndex < boardInfo.TileSpan.Length; tileIndex++)
                    boardInfo.TileSpan[tileIndex].ClearTrapIndicators();
            }
        }
#endif
    }
}
