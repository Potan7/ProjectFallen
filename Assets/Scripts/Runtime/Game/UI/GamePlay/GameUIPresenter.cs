using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using FishNet;
using ObservableCollections;
using Runtime.Game.Network;
using R3;
using Runtime.Game.Card;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.Game.UI.GamePlay
{
    public class GameUIPresenter : IAsyncStartable, IDisposable
    {
        private readonly GameUIView _view;
        private readonly GameUIState _state;
        private readonly NetworkGameManager _networkGameManager;
        private readonly ICardDatabase _cardDatabase;
        private readonly CardFlowService _cardFlowService;

        private readonly List<HandCard> _previousHand = new();
        private readonly Dictionary<int, HandCard> _previousCardsByInstanceId = new();
        private readonly Dictionary<int, HandCard> _currentCardsByInstanceId = new();

        private bool _diceRolled;
        
        // R3 구독 취소용
        private DisposableBag _disposableBag = new();
        private CancellationTokenSource _presenterCts;

        public GameUIPresenter(
            GameUIView view, 
            GameUIState state, 
            NetworkGameManager networkGameManager, 
            ICardDatabase cardDatabase,
            CardFlowService cardFlowService)
        {
            _view = view;
            _state = state;
            _networkGameManager = networkGameManager;
            _cardDatabase = cardDatabase;
            _cardFlowService = cardFlowService;
        }

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            _presenterCts = CancellationTokenSource.CreateLinkedTokenSource(cancellation);

            await UniTask.WaitUntil(this, (t) => t._networkGameManager.IsClientInitialized, 
                cancellationToken: cancellation);
            
            // Model(상태)의 변화를 감지하여 View를 갱신하도록 R3 바인딩
            _state.CurrentTurnPlayerId
                .Subscribe(this, (id, p) =>
                {
                    p._view.UpdateCurrentPlayer(id);
                    p._diceRolled = false;
                })
                .AddTo(ref _disposableBag);
            
            _state.LastDiceResult
                .Subscribe(this, (result, p) => p._view.UpdateDiceResultText(result))
                .AddTo(ref _disposableBag);

            _state.LocalPlayerHand
                .Where(cards => cards != null)
                .Subscribe(this, (cards, p) => p.RefreshHandDiff(cards))
                .AddTo(ref _disposableBag);
            
            // View의 이벤트를 감지하여 서버(Model)에 신호 전달
            _view.OnRollDiceClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Where(this, (_, presenter) => !presenter._diceRolled)
                .Subscribe(this, (_, p) =>
                {
                    p._networkGameManager.RequestRollDiceFromLocalPlayer();
                    p._diceRolled = true;
                })
                .AddTo(ref _disposableBag);

            _view.OnCardClicked
                .ThrottleFirst(TimeSpan.FromMilliseconds(300))
                .Where(this, (_, presenter) => !presenter._diceRolled)
                .Subscribe(this, (id, presenter) => presenter.HandleCardClicked(id))
                .AddTo(ref _disposableBag);
            
            _view.SetPlayerId(_networkGameManager.ClientManager.Connection.ClientId);
        }

        public void Dispose()
        {
            _disposableBag.Dispose();
            _presenterCts?.Cancel();
            _presenterCts?.Dispose();
            _presenterCts = null;
        }

        private void HandleCardClicked(int cardInstanceId)
        {
            int localPlayerId = _networkGameManager.ClientManager.Connection.ClientId;
            if (localPlayerId != _state.CurrentTurnPlayerId.CurrentValue)
            {
                return;
            }

            HandleCardClickedAsync(cardInstanceId, localPlayerId, _presenterCts.Token).Forget();
        }

        private async UniTaskVoid HandleCardClickedAsync(int cardInstanceId, int localPlayerId, CancellationToken cancellationToken)
        {
            CardUseSelection selection = await _cardFlowService.ClientPrepareTargetAsync(
                cardInstanceId,
                localPlayerId,
                cancellationToken);
            if (selection.IsValid)
            {
                _networkGameManager.RequestUseCardFromLocalPlayer(cardInstanceId, selection);
            }
        }

        
        private void RefreshHandDiff(List<HandCard> hand)
        {
            BuildCardsByInstanceId(_previousHand, _previousCardsByInstanceId);
            BuildCardsByInstanceId(hand, _currentCardsByInstanceId);
            
            foreach (var (id, handCard) in _currentCardsByInstanceId)
            {
                if (_previousCardsByInstanceId.ContainsKey(id))
                    continue;

                CardData card = _cardDatabase.GetCardData(handCard.CardId);
                if (card != null)
                    _view.AddHandCard(handCard, card);
            }

            foreach (var pair in _previousCardsByInstanceId)
            {
                if (_currentCardsByInstanceId.ContainsKey(pair.Key))
                    continue;

                _view.RemoveHandCard(pair.Key);
            }

            _previousHand.Clear();
            _previousHand.AddRange(hand);
        }

        private static void BuildCardsByInstanceId(List<HandCard> source, Dictionary<int, HandCard> target)
        {
            target.Clear();

            foreach (HandCard handCard in source)
            {
                target[handCard.InstanceId] = handCard;
            }
        }
    }
}
