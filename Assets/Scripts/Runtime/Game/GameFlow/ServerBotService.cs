using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.Network;
using UnityEngine;
using VContainer.Unity;

namespace Runtime.Game.GameFlow
{
    // 봇은 자신의 손패와 공개 상태만 보고 고르며, 실제 효과와 검증은 기존 서버 흐름을 사용합니다.
    public sealed class ServerBotService : ITickable
    {
        private readonly IGameFlowService _game;
        private readonly TurnFlowService _turns;
        private readonly NetworkPlayerRegistry _players;
        private readonly ICardDatabase _cards;
        private readonly ICardEffectResolver _effects;
        private readonly CardFlowService _cardFlow;
        private readonly CardResponseCoordinator _responses;
        private readonly DiceTurnService _dice;
        private readonly IBoardService _board;
        private readonly NetworkGameManager _network;
        private readonly GameSessionSettings _settings;
        private readonly PlayerStatisticsService _statistics;
        private bool _takingTurn;
        private double _nextActionAt;

        public ServerBotService(IGameFlowService game, TurnFlowService turns,
            NetworkPlayerRegistry players, ICardDatabase cards, ICardEffectResolver effects,
            CardFlowService cardFlow, CardResponseCoordinator responses, DiceTurnService dice,
            IBoardService board, NetworkGameManager network, GameSessionSettings settings,
            PlayerStatisticsService statistics)
        {
            _game = game; _turns = turns; _players = players; _cards = cards; _effects = effects;
            _cardFlow = cardFlow; _responses = responses; _dice = dice; _board = board;
            _network = network; _settings = settings; _statistics = statistics;
        }

        public void Tick()
        {
            if (!InstanceFinder.IsServerStarted || _settings.CancellationToken.IsCancellationRequested ||
                _settings.IsPaused || _game.IsGameOver || _settings.GameTime < _nextActionAt) return;
            _nextActionAt = _settings.GameTime + .7d;

            // 턴 처리 중에도 다른 봇의 카운터 응답은 계속 처리합니다.
            if (_responses.WaitsForCounter)
            {
                RespondToCard();
                return;
            }
            if (_takingTurn || _cardFlow.IsCardUsePending || _turns.Phase != GameTurnPhase.Action) return;
            int id = _game.CurrentTurnPlayerId.CurrentValue;
            if (_players.TryGet(id, out NetworkPlayer player) && player.IsBot)
                TakeTurnAsync(player).Forget();
        }

        private async UniTaskVoid TakeTurnAsync(NetworkPlayer player)
        {
            _takingTurn = true;
            try
            {
                // 무제한 행동 효과가 있어도 봇은 턴당 최대 세 장만 시도한 뒤 주사위를 굴립니다.
                for (int attempt = 0; attempt < 3 && _game.IsPlayerTurn(player.PlayerId); attempt++)
                {
                    await _settings.WaitUntilResumedAsync();
                    if (!TryChooseAction(player, out HandCard hand, out CardUseSelection selection)) break;
                    bool used = await _cardFlow.ServerTryUseCardAsync(player, hand.InstanceId, selection,
                        InstanceFinder.ServerManager.Clients.Count, _network, _network);
                    if (!used) break;
                    _statistics.Increment(player.PlayerId, PlayerStatistic.CardsUsed);
                    await _settings.DelayAsync(.6d);
                }
                await _settings.WaitUntilResumedAsync();
                if (_game.IsPlayerTurn(player.PlayerId) && _turns.Phase == GameTurnPhase.Action &&
                    !_cardFlow.IsCardUsePending)
                    await _dice.HandleRollDiceAsync(player.PlayerId,
                        InstanceFinder.ServerManager.Clients.Count, _network, _network);
            }
            catch (OperationCanceledException) { }
            finally { _takingTurn = false; }
        }

        private bool TryChooseAction(NetworkPlayer player, out HandCard chosen, out CardUseSelection selection)
        {
            chosen = default; selection = CardUseSelection.Invalid;
            IReadOnlyList<HandCard> hand = player.ServerHand;
            if (hand.Count == 0) return false;
            int start = UnityEngine.Random.Range(0, hand.Count);
            for (int i = 0; i < hand.Count; i++)
            {
                HandCard candidate = hand[(start + i) % hand.Count];
                if (!_cards.TryGetCardData(candidate.NamespaceId, out CardData card) ||
                    card.cardType == CardType.Counter || !_cardFlow.ServerCanUseActionCard(card)) continue;
                foreach (CardUseSelection target in GetSelections(player.PlayerId, card))
                {
                    if (!_responses.IsSelectionValid(player.PlayerId, target, card) ||
                        !_effects.CanPlayCard(player.PlayerId, target, card)) continue;
                    chosen = candidate; selection = target; return true;
                }
            }
            return false;
        }

        private void RespondToCard()
        {
            int playId = _responses.PendingCardPlayId;
            int entryId = _responses.PendingEntryId;
            foreach (int id in _players.GetSortedPlayerIds())
            {
                if (!_players.TryGet(id, out NetworkPlayer player) || !player.IsBot) continue;
                // 상대 손패나 비공개 함정은 판단에 사용하지 않습니다.
                foreach (HandCard hand in player.ServerHand)
                {
                    if (!_cards.TryGetCardData(hand.NamespaceId, out CardData card) || card.cardType != CardType.Counter)
                        continue;
                    foreach (CardUseSelection selection in GetSelections(id, card))
                    {
                        if (!_responses.ServerTryUseCounterCard(player, hand.InstanceId, playId, entryId, selection, _network))
                            continue;
                        _statistics.Increment(id, PlayerStatistic.CardsUsed);
                        return; // 새 대응 창은 다음 틱에서 처리합니다.
                    }
                }
                _responses.ServerRegisterNoResponse(playId, entryId, player.ResponseParticipantId);
            }
        }

        private IEnumerable<CardUseSelection> GetSelections(int ownerId, CardData card)
        {
            var mode = card.targetSelector?.SelectionMode ?? CardTargetSelector.CardTargetSelectionMode.Self;
            if (mode == CardTargetSelector.CardTargetSelectionMode.Self)
            { yield return new CardUseSelection(ownerId); yield break; }
            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectNumber)
            { yield return new CardUseSelection(ownerId, UnityEngine.Random.Range(1, 7)); yield break; }
            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectDirection)
            { yield return new CardUseSelection(ownerId, UnityEngine.Random.value < .5f ? -1 : 1); yield break; }
            List<int> ids = _players.GetSortedPlayerIds();
            int start = UnityEngine.Random.Range(0, ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                int targetId = ids[(start + i) % ids.Count];
                if (mode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile)
                {
                    _players.TryGet(targetId, out NetworkPlayer target);
                    int tile = Mathf.Clamp(target.CurrentPosition.Value + UnityEngine.Random.Range(1, 7), 0, _board.TrackLength - 1);
                    yield return new CardUseSelection(targetId, tile);
                }
                else yield return new CardUseSelection(targetId);
            }
        }
    }
}
