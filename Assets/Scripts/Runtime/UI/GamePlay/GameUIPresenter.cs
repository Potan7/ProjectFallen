using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using FishNet;
using Runtime.Network;
using R3;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Runtime.UI.GamePlay
{
    public class GameUIPresenter : IAsyncStartable, IDisposable
    {
        private readonly GameUIView _view;
        private readonly GameUIState _state;
        private readonly NetworkGameManager _networkGameManager;
        
        // R3 구독 취소용
        private DisposableBag _disposableBag = new();

        [Inject]
        public GameUIPresenter(GameUIView view, GameUIState state, NetworkGameManager networkGameManager)
        {
            _view = view;
            _state = state;
            _networkGameManager = networkGameManager;
        }

        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            await UniTask.WaitUntil(this, (t) => t._networkGameManager.IsClientInitialized, 
                cancellationToken: cancellation);
            
            // 1. Model(상태)의 변화를 감지하여 View를 갱신하도록 R3 바인딩
            _state.CurrentTurnPlayerId
                .Subscribe(this, (id, p) => p._view.UpdateTurnText(id))
                .AddTo(ref _disposableBag);
            _state.LastDiceResult
                .Subscribe(this, (result, p) => p._view.UpdateDiceResultText(result))
                .AddTo(ref _disposableBag);
            // 2. View의 이벤트를 감지하여 서버(Model)에 신호 전달
            _view.OnRollDiceClicked += HandleRollDiceClicked;
            
            _view.SetPlayerId(InstanceFinder.ClientManager.Connection.ClientId);
        }

        private void HandleRollDiceClicked()
        {
            // 서버에 자동 ClientId 감지 롤링 요청 전송
            _networkGameManager.RequestRollDiceFromLocalPlayer();
        }
        
        public void Dispose()
        {
            // 이벤트 등록 해제
            _view.OnRollDiceClicked -= HandleRollDiceClicked;
            
            // 모든 R3 구독을 일괄 해제
            _disposableBag.Dispose();
        }
    }
}