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

        private Mesh _coneMesh;
        
        private GameUIState _uiState;
        private BoardGeneratorView _boardGenerator;
        private NetworkGameManager _networkGameManager;
        private LocalPlayerContext _localPlayerContext;
        private Action<PlayerPieceView> _onClicked;

        public int PlayerId { get; private set; }
        public int CurrentTileIndex => _currentTileIndex;

        private int _currentTileIndex = 0; 
        private readonly Queue<PlayerMovementData> _movementQueue = new();
        private bool _isProcessingMovementQueue;

        private Vector3 _start;
        private Vector3 _end;
        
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
                    await PlayMovementAsync(data);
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
                        await JumpToNextTile(startPos, endPos);
                        _currentTileIndex = nextIndex;
                    }
                    break;

                case MovementType.Teleport:
                    // 마법 카드, 포탈 등으로 인한 순간이동 연출 (0.2초 대기 후 즉시 좌표 세팅)
                    Vector3 destPos = _boardGenerator.GetTileWorldPosition(PlayerId, data.ToIndex);
                    transform.position = destPos;
                    _currentTileIndex = data.ToIndex;
                    await UniTask.Delay(TimeSpan.FromSeconds(0.2f), cancellationToken: destroyCancellationToken);
                    break;

                case MovementType.Slide:
                    // 칸 인덱스를 보간해 코너에서도 판 중앙을 가로지르지 않는다.
                    await LMotion.Create((float)_currentTileIndex, (float)data.ToIndex, 0.65f)
                        .WithEase(Ease.OutQuad)
                        .Bind(this, (position, view) =>
                        {
                            view.transform.position = view._boardGenerator.GetMovementWorldPosition(view.PlayerId, position);
                        })
                        .ToUniTask(cancellationToken: destroyCancellationToken);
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
