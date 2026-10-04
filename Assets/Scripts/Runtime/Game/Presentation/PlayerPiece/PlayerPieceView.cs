using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Network;
using Runtime.Game.Serialization;
using Runtime.Game.UI.GamePlay;
using UnityEngine;
using UnityEngine.EventSystems;
using VContainer;

namespace Runtime.Game.Presentation.PlayerPiece
{
    public class PlayerPieceView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const int InvalidPointerId = int.MinValue;
        
        [SerializeField] private float jumpDuration = 0.35f; 
        [SerializeField] private float jumpHeight = 0.6f;
        [SerializeField] private MeshFilter coneMeshFilter;
        [SerializeField] private MeshRenderer[] pieceRenderers;
        [SerializeField] private Transform localPlayerMarker;
        [SerializeField] private GameObject rangeEffectCasterIndicator;
        [SerializeField] private GameObject rangeEffectTargetIndicator;

        private Mesh _coneMesh;
        
        private GameUIState _uiState;
        private BoardGeneratorView _boardGenerator;
        private NetworkGameManager _networkGameManager;
        private LocalPlayerContext _localPlayerContext;
        private Action<PlayerPieceView> _onClicked;

        public int PlayerId { get; private set; }
        public int CurrentTileIndex => _currentTileIndex;
        public float VisualTilePosition { get; private set; }

        private int _currentTileIndex = 0; 
        private readonly Queue<PlayerMovementData> _movementQueue = new();
        private bool _isProcessingMovementQueue;
        private PlayerMovementData _activeMovement;

        private Vector3 _start;
        private Vector3 _end;
        private int _jumpDestinationIndex;
        
        private int _pressedPointerId = InvalidPointerId;

        #region Init

        private void Awake()
        {
            const int segments = 24;
            const float radius = 0.42f;
            const float height = 1.05f;

            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 6];
            vertices[0] = new Vector3(0f, height, 0f);
            vertices[1] = Vector3.zero;

            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                vertices[i + 2] = new Vector3(
                    Mathf.Cos(angle) * radius,
                    0f,
                    Mathf.Sin(angle) * radius);

                int next = (i + 1) % segments;
                int triangle = i * 6;
                triangles[triangle] = 0;
                triangles[triangle + 1] = next + 2;
                triangles[triangle + 2] = i + 2;
                triangles[triangle + 3] = 1;
                triangles[triangle + 4] = i + 2;
                triangles[triangle + 5] = next + 2;
            }

            _coneMesh = new Mesh { name = "Player Piece Cone" };
            _coneMesh.SetVertices(vertices);
            _coneMesh.SetTriangles(triangles, 0);
            _coneMesh.RecalculateNormals();
            _coneMesh.RecalculateBounds();
            coneMeshFilter.sharedMesh = _coneMesh;
        }

        [Inject]
        public void Construct(
            GameUIState uiState,
            BoardGeneratorView boardGenerator,
            NetworkGameManager networkGameManager,
            LocalPlayerContext localPlayerContext)
        {
            _uiState = uiState;
            _boardGenerator = boardGenerator;
            _networkGameManager = networkGameManager;
            _localPlayerContext = localPlayerContext;
        }

        public void Initialize(
            int playerId,
            Action<PlayerPieceView> onClicked)
        {
            PlayerId = playerId;
            transform.localScale *= 0.5f;
            _onClicked = onClicked;
            transform.position = _boardGenerator.GetTileWorldPosition(PlayerId, 0);

            // 로컬 플레이의 조작 대상 변경도 표시와 함께 반영합니다.
            _localPlayerContext.ActivePlayerId
                .Subscribe(this, (playerId, view) =>
                {
                    if (view.localPlayerMarker != null)
                        view.localPlayerMarker.gameObject.SetActive(playerId == view.PlayerId);
                })
                .AddTo(destroyCancellationToken);

            Color pieceColor = GetPieceColor(
                _boardGenerator.GetPlayerBoardInfo(PlayerId).PlayerLine);
            var propBlock = new MaterialPropertyBlock();
            for (int i = 0; i < pieceRenderers.Length; i++)
            {
                if (pieceRenderers[i] == null)
                    continue;

                pieceRenderers[i].GetPropertyBlock(propBlock);
                propBlock.SetColor("_BaseColor", pieceColor);
                propBlock.SetColor("_Color", pieceColor);
                pieceRenderers[i].SetPropertyBlock(propBlock);
            }

            // 2. 서버가 보내는 이동 연출 명령(Subject) 구독 개시
            _uiState.OnPlayMovementPresentation
                .Where(this, (data, view) => data.PlayerId == view.PlayerId)
                .Subscribe(this, (data, view) => view.EnqueueMovement(data))
                .AddTo(destroyCancellationToken);
        }

        #endregion

        private void LateUpdate()
        {
            if (localPlayerMarker == null || !localPlayerMarker.gameObject.activeSelf)
                return;

            Camera viewCamera = Camera.main;
            if (viewCamera != null)
                localPlayerMarker.rotation = viewCamera.transform.rotation;
        }

        public void SetRangeEffectIndicators(bool isCaster, bool isAffected)
        {
            if (rangeEffectCasterIndicator != null)
                rangeEffectCasterIndicator.SetActive(isCaster);
            if (rangeEffectTargetIndicator != null)
                rangeEffectTargetIndicator.SetActive(isAffected);
        }

        #region Movement Handling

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
                    _activeMovement = data;
                    try
                    {
                        await PlayMovementAsync(data);
                        UpdateFollowingPieces(data.ToIndex, complete: true);
                    }
                    finally
                    {
                        _activeMovement = default;
                    }
                    _networkGameManager.CmdNotifyMovementComplete(data.PresentationId);
                }
            }
            catch (OperationCanceledException)
            {
                _movementQueue.Clear();
            }
            finally
            {
                _isProcessingMovementQueue = false;
            }
        }

        private async UniTask PlayMovementAsync(PlayerMovementData data)
        {
            if (data.Path != null && data.Path.Length > 0)
            {
                foreach (MovementPathStep step in data.Path)
                {
                    if (step.MoveType == MovementType.WalkAndJump)
                    {
                        await JumpToNextTile(
                            _boardGenerator.GetTileWorldPosition(PlayerId, _currentTileIndex),
                            _boardGenerator.GetTileWorldPosition(PlayerId, step.ToIndex), step.ToIndex);
                    }
                    else if (step.MoveType == MovementType.Teleport)
                    {
                        transform.position = _boardGenerator.GetTileWorldPosition(PlayerId, step.ToIndex);
                        VisualTilePosition = step.ToIndex;
                        UpdateFollowingPieces(step.ToIndex);
                    }
                    else
                        await SlideToAsync(step.ToIndex, step.ToIndex == data.ToIndex ? 0.18f : 0.65f);
                    _currentTileIndex = step.ToIndex;
                    VisualTilePosition = step.ToIndex;
                }
                return;
            }

            // 1. 이동 타입에 따른 비주얼 연출 분기 처리
            switch (data.MoveType)
            {
                case MovementType.WalkAndJump:
                    // 주사위 롤 등에 의한 1칸씩 순차적 점프 이동 연출
                    int direction = Math.Sign(data.ToIndex - _currentTileIndex);
                    while (_currentTileIndex != data.ToIndex)
                    {
                        int nextIndex = _currentTileIndex + direction;
                        Vector3 startPos = _boardGenerator.GetTileWorldPosition(PlayerId, _currentTileIndex);
                        Vector3 endPos = _boardGenerator.GetTileWorldPosition(PlayerId, nextIndex);
                        await JumpToNextTile(startPos, endPos, nextIndex);
                        _currentTileIndex = nextIndex;
                    }
                    break;

                case MovementType.Teleport:
                    // 마법 카드, 포탈 등으로 인한 순간이동 연출 (0.2초 대기 후 즉시 좌표 세팅)
                    Vector3 destPos = _boardGenerator.GetTileWorldPosition(PlayerId, data.ToIndex);
                    transform.position = destPos;
                    _currentTileIndex = data.ToIndex;
                    VisualTilePosition = data.ToIndex;
                    if (data.FollowingMovements != null && data.FollowingMovements.Length > 0)
                    {
                        // 순간이동에도 대상은 즉시 슬라이딩을 시작하고 함께 완료 보고합니다.
                        await LMotion.Create((float)data.FromIndex, (float)data.ToIndex, 0.65f)
                            .WithEase(Ease.OutQuad)
                            .Bind(this, (position, view) => view.UpdateFollowingPieces(position))
                            .ToUniTask(cancellationToken: destroyCancellationToken);
                    }
                    else
                        await UniTask.Delay(TimeSpan.FromSeconds(0.2f), cancellationToken: destroyCancellationToken);
                    break;

                case MovementType.Slide:
                    // 칸 인덱스를 보간해 코너에서도 판 중앙을 가로지르지 않는다.
                    await SlideToAsync(data.ToIndex, 0.65f);
                    _currentTileIndex = data.ToIndex;
                    break;
            }
            VisualTilePosition = _currentTileIndex;

        }

        private UniTask SlideToAsync(int destination, float duration)
        {
            return LMotion.Create(VisualTilePosition, (float)destination, duration)
                .WithEase(Ease.OutQuad)
                .Bind(this, (position, view) =>
                {
                    view.transform.position = view._boardGenerator.GetMovementWorldPosition(view.PlayerId, position);
                    view.VisualTilePosition = position;
                    view.UpdateFollowingPieces(position);
                })
                .ToUniTask(cancellationToken: destroyCancellationToken);
        }

        private void UpdateFollowingPieces(float casterPosition, bool complete = false)
        {
            FollowingMovementData[] followers = _activeMovement.FollowingMovements;
            for (int i = 0; i < (followers?.Length ?? 0); i++)
            {
                FollowingMovementData movement = followers[i];
                PlayerPieceView piece = _boardGenerator.GetPlayerPiece(movement.PlayerId);
                if (piece == null)
                    continue;

                float position = complete ? movement.ToIndex :
                    movement.GetVisualPosition(casterPosition, _activeMovement.ToIndex);
                piece.transform.position = _boardGenerator.GetMovementWorldPosition(piece.PlayerId, position);
                piece.VisualTilePosition = position;
                if (complete)
                    piece._currentTileIndex = movement.ToIndex;
            }
        }

        private async UniTask JumpToNextTile(Vector3 start, Vector3 end, int nextTileIndex)
        {
            _start = start;
            _end = end;
            _jumpDestinationIndex = nextTileIndex;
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
                    target.VisualTilePosition = Mathf.Lerp(target._currentTileIndex, target._jumpDestinationIndex, t);
                    target.UpdateFollowingPieces(target.VisualTilePosition);
                }).ToUniTask(cancellationToken: destroyCancellationToken);
        }

        #endregion

        #region Mouse Interaction Handling

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            _pressedPointerId = eventData.pointerId;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            bool isSamePointer =
                eventData.button == PointerEventData.InputButton.Left &&
                eventData.pointerId == _pressedPointerId;

            _pressedPointerId = InvalidPointerId;
            if (!isSamePointer)
                return;

            GameObject releasedObject = eventData.pointerCurrentRaycast.gameObject;
            PlayerPieceView releasedPiece = releasedObject != null
                ? releasedObject.GetComponentInParent<PlayerPieceView>()
                : null;

            // 누른 말과 뗀 말이 같을 때만 클릭으로 전달합니다.
            if (releasedPiece == this)
                _onClicked?.Invoke(this);
        }

        private void OnDisable()
        {
            _pressedPointerId = InvalidPointerId;
        }

        private void OnDestroy()
        {
            if (_coneMesh != null)
                Destroy(_coneMesh);
        }

        #endregion

        private static Color GetPieceColor(int playerLine)
        {
            return playerLine switch
            {
                0 => Color.red,
                1 => Color.blue,
                2 => Color.green,
                _ => Color.yellow,
            };
        }
    }
}
