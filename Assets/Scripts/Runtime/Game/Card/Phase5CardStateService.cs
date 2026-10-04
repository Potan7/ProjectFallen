using System;
using System.Collections.Generic;
using Runtime.Game.GameFlow;
using Runtime.Game.Network;
using Runtime.Game.Serialization;

namespace Runtime.Game.Card
{
    public sealed class Phase5CardStateService
    {
        private readonly NetworkPlayerRegistry _players;
        private readonly ICardService _cards;
        private readonly IGameFlowService _gameFlow;
        private readonly HashSet<int> _lawlessPlayers = new();
        private readonly Dictionary<int, int> _buttons = new();
        public event Action Changed;

        public Phase5CardStateService(NetworkPlayerRegistry players, ICardService cards, IGameFlowService gameFlow)
        {
            _players = players;
            _cards = cards;
            _gameFlow = gameFlow;
        }

        public bool IsLawless(int playerId) => _lawlessPlayers.Contains(playerId);

        public void ArmLawless(int playerId)
        {
            if (_lawlessPlayers.Add(playerId)) Changed?.Invoke();
        }

        public void ArmButton(int playerId)
        {
            _buttons[playerId] = 5;
            Changed?.Invoke();
        }

        public void ProcessArrival(int playerId, int destination)
        {
            if (destination != 0 || _buttons.Count == 0) return;
            // 최종 승리 판정보다 먼저 해제합니다. 함정으로 다시 밀려나도 도착은 유효합니다.
            bool changed = false;
            foreach (int owner in new List<int>(_buttons.Keys))
                if (owner != playerId) changed |= _buttons.Remove(owner);
            if (changed) Changed?.Invoke();
        }

        public bool ProcessTurnStarted(INetworkGameStateBroadcaster broadcaster)
        {
            if (_gameFlow.IsGameOver) return true;
            bool changed = false;
            foreach (int owner in new List<int>(_buttons.Keys))
            {
                changed = true;
                if (!_players.TryGet(owner, out _))
                {
                    _buttons.Remove(owner);
                    continue;
                }
                int remaining = _buttons[owner] - 1;
                if (remaining > 0) _buttons[owner] = remaining;
                else
                {
                    _buttons.Clear();
                    Changed?.Invoke();
                    if (_gameFlow.TryEndGame(owner)) broadcaster?.BroadcastVictory(owner);
                    return true;
                }
            }
            if (changed) Changed?.Invoke();
            return false;
        }

        public void RefreshLawlessHand(int playerId, GameplayResolutionOutput output)
        {
            if (!IsLawless(playerId) || !_players.TryGet(playerId, out NetworkPlayer player)) return;
            output.AddDiscardEvent(playerId, player.ServerDiscardRandomCards(player.HandCount.Value));
            for (int i = 0; i < 5; i++)
                if (_cards.TryDrawCard(CardPoolIds.EffectDraw, out string card)) player.ServerAddCard(card);
            output.AddGameLog($"[무법지대] P{playerId + 1}의 손패를 새 카드 5장으로 교체합니다.");
        }

        public void CollectPersistentEffects(List<PersistentCardEffectState> effects)
        {
            foreach (int playerId in _lawlessPlayers)
                effects.Add(new PersistentCardEffectState { Kind = PersistentCardEffectKind.Lawless, PlayerId = playerId });
            foreach (var button in _buttons)
                effects.Add(new PersistentCardEffectState { Kind = PersistentCardEffectKind.RedButton, PlayerId = button.Key, RemainingTurns = button.Value });
        }

        public void Clear()
        {
            _lawlessPlayers.Clear();
            _buttons.Clear();
            Changed?.Invoke();
        }
    }
}
