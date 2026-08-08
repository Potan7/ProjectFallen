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
        
        private GameUIState _uiState;
        private BoardGeneratorView _view;
        private Transform _focusAnchor;
        private Transform _logicalTarget;
        private bool _isManualNavigation;
        private bool _isConstructed;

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
            if (!_isManualNavigation && _logicalTarget != null && _focusAnchor != null)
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
            if (_focusAnchor == null)
                return;

            if (!_isManualNavigation && _logicalTarget != null)
                _focusAnchor.position = _logicalTarget.position;

            _isManualNavigation = true;
            _view.HideSlotDescription();
        }

        public void MoveManual(Vector3 worldDelta)
        {
            if (_focusAnchor == null || worldDelta.sqrMagnitude <= Mathf.Epsilon)
                return;

            BeginManualNavigation();
            _focusAnchor.position += worldDelta;
        }

        public void ResumeFocus()
        {
            _isManualNavigation = false;
            if (_logicalTarget != null && _focusAnchor != null)
                _focusAnchor.position = _logicalTarget.position;
            _view.ShowSlotDescription(_logicalTarget?.GetComponent<TileObject>());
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
