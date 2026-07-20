using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using FishNet;
using LitMotion;
using LitMotion.Extensions;
using ObservableCollections;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using Runtime.Game.UI.GamePlay;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Presentation
{
    public class PlayerPieceView : MonoBehaviour
    {
        [SerializeField] private float jumpDuration = 0.35f; 
        [SerializeField] private float jumpHeight = 0.6f;
        
        private GameUIState _uiState;
        private BoardGeneratorView _boardGenerator;
        private NetworkGameManager _networkGameManager;
        
        private int _targetPlayerId; 
        public int PlayerId => _targetPlayerId; 
        private int _currentTileIndex = 0; 
        private readonly Queue<PlayerMovementData> _movementQueue = new();
        private bool _isProcessingMovementQueue;

        private Vector3 _start;
        private Vector3 _end;
        
        [Inject]
        public void Construct(GameUIState uiState, BoardGeneratorView boardGenerator, NetworkGameManager networkGameManager)
        {
            _uiState = uiState;
            _boardGenerator = boardGenerator;
            _networkGameManager = networkGameManager;
        }
        
        
        public void Initialize(int playerId)
        {
            _targetPlayerId = playerId;
            transform.position = _boardGenerator.GetTileWorldPosition(_targetPlayerId, 0);

            // 2. 서버가 보내는 이동 연출 명령(Subject) 구독 개시
            _uiState.OnPlayMovementPresentation
                .Where(this, (data, view) => data.PlayerId == view._targetPlayerId)
                .Subscribe(this, (data, view) => view.EnqueueMovement(data))
                .AddTo(destroyCancellationToken);
        }

        /// <summary>
        /// 서버의 연출 지시 패킷을 받아 이동 타입별로 연출을 실행하고, 종료 시 서버에 완료를 알리는 핵심 연출 핸들러입니다.
        /// </summary>
        private void EnqueueMovement(PlayerMovementData data)
        {
            _movementQueue.Enqueue(data);
            if (!_isProcessingMovementQueue)
                ProcessMovementQueueAsync().Forget();
        }

        private async UniTaskVoid ProcessMovementQueueAsync()
        {
            if (_isProcessingMovementQueue)
                return;

            _isProcessingMovementQueue = true;
            try
            {
                while (_movementQueue.Count > 0)
                {
                    PlayerMovementData data = _movementQueue.Dequeue();
                    await PlayMovementAsync(data);
                    _networkGameManager.CmdNotifyMovementComplete(data.PresentationId);
                }
            }
            finally
            {
                _isProcessingMovementQueue = false;
            }
        }

        private async UniTask PlayMovementAsync(PlayerMovementData data)
        {

            // 1. 이동 타입에 따른 비주얼 연출 분기 처리
            switch (data.MoveType)
            {
                case MovementType.WalkAndJump:
                    // 주사위 롤 등에 의한 1칸씩 순차적 점프 이동 연출
                    int direction = Math.Sign(data.ToIndex - _currentTileIndex);
                    while (_currentTileIndex != data.ToIndex)
                    {
                        int nextIndex = _currentTileIndex + direction;
                        Vector3 startPos = _boardGenerator.GetTileWorldPosition(_targetPlayerId, _currentTileIndex);
                        Vector3 endPos = _boardGenerator.GetTileWorldPosition(_targetPlayerId, nextIndex);
                        await JumpToNextTile(startPos, endPos);
                        _currentTileIndex = nextIndex;
                    }
                    break;

                case MovementType.Teleport:
                    // 마법 카드, 포탈 등으로 인한 순간이동 연출 (0.2초 대기 후 즉시 좌표 세팅)
                    Vector3 destPos = _boardGenerator.GetTileWorldPosition(_targetPlayerId, data.ToIndex);
                    transform.position = destPos;
                    _currentTileIndex = data.ToIndex;
                    await UniTask.Delay(TimeSpan.FromSeconds(0.2f));
                    break;

                case MovementType.Slide:
                    // 함정 등으로 미끄러져 밀려나는 슬라이딩 연출 (0.5초 Direct Lerp 트윈)
                    Vector3 slideStart = transform.position;
                    Vector3 slideEnd = _boardGenerator.GetTileWorldPosition(_targetPlayerId, data.ToIndex);
                    await LMotion.Create(slideStart, slideEnd, 0.5f)
                        .WithEase(Ease.OutQuad)
                        .BindToPosition(transform)
                        .ToUniTask();
                    _currentTileIndex = data.ToIndex;
                    break;
            }

            // 2. [완료 보고 통보]: 연출이 정상적으로 종료되었음을 서버에 보고합니다.
                // 내 로컬 커넥션 ID를 서버에 보고
        }
        
        private async UniTask JumpToNextTile(Vector3 start, Vector3 end)
        {
            _start = start;
            _end = end;
            await LMotion.Create(0f, 1f, jumpDuration)
                .WithEase(Ease.InOutSine)
                .Bind(this, (t, target) =>
                {
                    // 1. 시작점에서 끝점으로 X, Z(혹은 Y 기반) 선형 이동
                    Vector3 currentPos = Vector3.Lerp(target._start, target._end, t);

                    // 2. 2차 방정식(Quadratic)을 이용한 점프 포물선 계산
                    // t가 0.5일 때 1이 되어 최고점(jumpHeight)에 도달하고, 1일 때 다시 0이 됨
                    float parabola = 4f * target.jumpHeight * t * (1f - t);
                    currentPos.y += parabola;

                    // 3. 연산이 모두 끝난 최종 좌표를 Transform에 한 번만 할당
                    target.transform.position = currentPos;
                }).ToUniTask();
        }
    }
}
