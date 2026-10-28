using System;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Game.Board;
using Runtime.Game.UI.GamePlay;
using Unity.Cinemachine;
using UnityEngine;
using VContainer;

namespace Runtime.Game.Presentation
{
    public class CameraTracker : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera cinemachineCamera;
        [SerializeField, Min(0.1f)] private float minimumZoomScale = 0.4f;
        [SerializeField, Min(0.1f)] private float maximumZoomScale = 3f;
        [SerializeField, Min(0.01f)] private float presentationTransitionDuration = 0.6f;

        private CinemachineFollow _follow;
        private float _initialFollowDistance;
        private float _initialOrthographicSize;
        private float _zoomScale = 1f;
        
        private GameUIState _uiState;
        private BoardGeneratorView _view;
        private Transform _focusAnchor;
        private Transform _logicalTarget;
        private bool _isManualNavigation;
        private bool _isConstructed;
        private bool _presentationZoomActive;
        private Vector3 _presentationFollowOffset;
        private float _presentationOrthographicSize;
        private bool _presentationWasManual;
        private Vector3 _presentationPreviousPosition;

        public event Action FocusChanged;
        public bool IsManualNavigation => _isManualNavigation;

        [Inject]
        public void Construct(GameUIState uiState, BoardGeneratorView view)
        {
            if (_isConstructed)
                return;

            _isConstructed = true;
            _uiState = uiState;
            _view = view;
            _follow = cinemachineCamera.GetComponent<CinemachineFollow>();
            _initialFollowDistance = _follow.FollowOffset.magnitude;
            _initialOrthographicSize = cinemachineCamera.Lens.OrthographicSize;

            // 실제 추적 대상을 움직이지 않고 앵커만 이동해 자동 포커스와 수동 이동을 전환한다.
            var focusObject = new GameObject("CameraFocusAnchor");
            _focusAnchor = focusObject.transform;
            cinemachineCamera.Target.TrackingTarget = _focusAnchor;
            
            _uiState.CurrentTurnPlayerId
                .Subscribe(this, (id, tracker) =>
                {
                    Transform targetTransform = tracker._view.GetPlayerPiece(id)?.transform;
                    tracker.SetFocusTarget(targetTransform);
                })
                .AddTo(destroyCancellationToken);

            _uiState.CameraTargetTransform
                .Subscribe(this, (trans, tracker) =>
                {
                    tracker.SetFocusTarget(trans);
                })
                .AddTo(destroyCancellationToken);
            
            UnityEngine.Debug.Log("Camera Tracker initialized");
        }

        private void LateUpdate()
        {
            if (!_presentationZoomActive && !_isManualNavigation && _logicalTarget != null && _focusAnchor != null)
                _focusAnchor.position = _logicalTarget.position;
        }

        private void OnDestroy()
        {
            _view?.HideSlotDescription();
            if (_focusAnchor != null)
                Destroy(_focusAnchor.gameObject);
        }

        public void BeginManualNavigation()
        {
            if (_presentationZoomActive || _focusAnchor == null)
                return;

            if (!_isManualNavigation && _logicalTarget != null)
                _focusAnchor.position = _logicalTarget.position;

            _isManualNavigation = true;
            _view.HideSlotDescription();
        }

        public void Zoom(float factor)
        {
            if (_presentationZoomActive) return;
            _zoomScale = Mathf.Clamp(_zoomScale * factor, minimumZoomScale,
                Mathf.Max(minimumZoomScale, maximumZoomScale));
            // 직교 카메라는 렌즈 크기, 원근 카메라는 대상과의 거리로 확대한다.
            if (cinemachineCamera.Lens.Orthographic)
                cinemachineCamera.Lens.OrthographicSize = _initialOrthographicSize * _zoomScale;
            else
                _follow.FollowOffset = _follow.FollowOffset.normalized * (_initialFollowDistance * _zoomScale);
        }

        public void Rotate(float degrees)
        {
            if (_presentationZoomActive) return;
            if (Mathf.Abs(degrees) <= Mathf.Epsilon)
                return;

            // WorldSpace Follow의 거리 벡터와 시선을 함께 돌려 현재 포커스를 중심으로 공전한다.
            Quaternion rotation = Quaternion.AngleAxis(degrees, Vector3.up);
            _follow.FollowOffset = rotation * _follow.FollowOffset;
            cinemachineCamera.transform.rotation = rotation * cinemachineCamera.transform.rotation;
        }

        public void MoveManual(Vector3 worldDelta)
        {
            if (_presentationZoomActive || _focusAnchor == null || _view.FieldSize <= 0f ||
                worldDelta.sqrMagnitude <= Mathf.Epsilon)
                return;

            BeginManualNavigation();
            Vector3 position = _focusAnchor.position + worldDelta;
            Vector3 center = _view.BoardCenter;
            float halfSize = _view.FieldSize * 0.5f;
            // 키보드와 드래그 모두 생성된 보드 바닥 안에서만 포커스를 이동합니다.
            position.x = Mathf.Clamp(position.x, center.x - halfSize, center.x + halfSize);
            position.z = Mathf.Clamp(position.z, center.z - halfSize, center.z + halfSize);
            _focusAnchor.position = position;
        }

        public void ResumeFocus()
        {
            if (_presentationZoomActive) return;
            _isManualNavigation = false;
            if (_logicalTarget != null && _focusAnchor != null)
                _focusAnchor.position = _logicalTarget.position;
            _view.ShowSlotDescription(_logicalTarget?.GetComponent<TileObject>());
        }

        public async UniTask<Transform> FocusOnPresentationAsync(Transform target, float cameraDistanceScale = 1f)
        {
            if (_focusAnchor == null)
                return null;

            Transform previous = _logicalTarget;
            _presentationZoomActive = true;
            _presentationWasManual = _isManualNavigation;
            _presentationPreviousPosition = _focusAnchor.position;
            _presentationFollowOffset = _follow.FollowOffset;
            _presentationOrthographicSize = cinemachineCamera.Lens.OrthographicSize;
            _view.HideSlotDescription();
            FocusChanged?.Invoke();
            // 수동 줌과 무관한 연출 배율을 사용하고 종료 시 원래 거리를 복구합니다.
            await TransitionPresentationAsync(target.position,
                _presentationFollowOffset.normalized * (_initialFollowDistance * cameraDistanceScale),
                _initialOrthographicSize * cameraDistanceScale);
            return previous;
        }

        public async UniTask RestorePresentationFocusAsync(Transform previous)
        {
            if (_focusAnchor == null || !_presentationZoomActive)
                return;

            Transform target = previous != null
                ? previous
                : _view.GetPlayerPiece(_uiState.CurrentTurnPlayerId.Value)?.transform;
            try
            {
                Vector3 position = !_presentationWasManual && target != null
                    ? target.position : _presentationPreviousPosition;
                await TransitionPresentationAsync(position, _presentationFollowOffset,
                    _presentationOrthographicSize);
            }
            finally
            {
                _presentationZoomActive = false;
                _isManualNavigation = _presentationWasManual;
                _logicalTarget = target;
                if (!_isManualNavigation)
                    _view.ShowSlotDescription(target?.GetComponent<TileObject>());
                FocusChanged?.Invoke();
            }
        }

        private async UniTask TransitionPresentationAsync(Vector3 position, Vector3 offset, float size)
        {
            Vector3 startPosition = _focusAnchor.position;
            Vector3 startOffset = _follow.FollowOffset;
            float startSize = cinemachineCamera.Lens.OrthographicSize;
            float elapsed = 0f;
            while (elapsed < presentationTransitionDuration)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
                elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, presentationTransitionDuration);
                float t = Mathf.SmoothStep(0f, 1f, elapsed / presentationTransitionDuration);
                _focusAnchor.position = Vector3.Lerp(startPosition, position, t);
                _follow.FollowOffset = Vector3.Lerp(startOffset, offset, t);
                cinemachineCamera.Lens.OrthographicSize = Mathf.Lerp(startSize, size, t);
            }
        }

        private void SetFocusTarget(Transform target)
        {
            if (target == null)
                return;

            _logicalTarget = target;
            // 턴이나 지정 타깃 변경은 수동 이동보다 우선해 새 대상으로 포커스를 복구한다.
            ResumeFocus();
            FocusChanged?.Invoke();
        }
    }
}
