using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using ObservableCollections;
using R3;
using Runtime.Board;
using Runtime.UI.GamePlay;
using UnityEngine;
using VContainer;

namespace Runtime.Presentation
{
    public class PlayerPieceView : MonoBehaviour
    {
        [SerializeField] private float jumpDuration = 0.35f; 
        [SerializeField] private float jumpHeight = 0.6f;     
        private GameUIState _uiState;
        private BoardGeneratorView _boardGenerator;
        
        private int _targetPlayerId; 
        private int _currentTileIndex = 0; 
        private bool _isMoving = false;

        private Vector3 _start;
        private Vector3 _end;
        
        [Inject]
        public void Construct(GameUIState uiState, BoardGeneratorView boardGenerator)
        {
            _uiState = uiState;
            _boardGenerator = boardGenerator;
        }
        public void Initialize(int playerId)
        {
            _targetPlayerId = playerId;
            transform.position = _boardGenerator.GetTileWorldPosition(_targetPlayerId, 0);

            var addStream = _uiState.PlayerPositions.ObserveAdd()
                .Select(e => e.Value);
            
            var replaceStream = _uiState.PlayerPositions.ObserveReplace()
                .Select(e => e.NewValue);

            Observable.Merge(addStream, replaceStream)
                .Where(this, (e, view) => e.Key == view._targetPlayerId)
                .Subscribe(this, (e, view) => 
                    view.StartSequenceMove(e.Value).Forget()
                )
                .AddTo(destroyCancellationToken);
            
            // _uiState.PlayerPositions.ObserveAdd()
            //     .Subscribe(this, (eventArgs, view) =>
            //     {
            //         if (eventArgs.Value.Key == _targetPlayerId)
            //         {
            //             StartSequenceMove(eventArgs.Value.Value).Forget();
            //         }
            //     })
            //     .AddTo(destroyCancellationToken);
        }
        
        private async UniTaskVoid StartSequenceMove(int targetIndex)
        {
            if (_isMoving) return;
            _isMoving = true;
            
            while (_currentTileIndex < targetIndex)
            {
                int nextIndex = _currentTileIndex + 1;
                Vector3 startPos = _boardGenerator.GetTileWorldPosition(_targetPlayerId, _currentTileIndex);
                Vector3 endPos = _boardGenerator.GetTileWorldPosition(_targetPlayerId, nextIndex);
                await JumpToNextTile(startPos, endPos);
                _currentTileIndex = nextIndex;
            }
            _isMoving = false;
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