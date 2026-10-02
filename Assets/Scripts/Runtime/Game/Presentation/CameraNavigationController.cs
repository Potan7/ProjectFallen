using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using R3;
using Runtime.Shared.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Game.Presentation
{
    public sealed class CameraNavigationController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera inputCamera;
        [SerializeField] private CameraTracker cameraTracker;
        [SerializeField] private Transform navigationPlaneOrigin;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float keyboardPanSpeed = 8f;
        [SerializeField, Min(0f)] private float pointerDragThreshold = 6f;
        [SerializeField] private Vector3 navigationPlaneLocalNormal = Vector3.up;
        [SerializeField, Min(0f)] private float rotationSpeed = 90f;
        [SerializeField, Range(0.01f, 0.5f)] private float zoomStep = 0.1f;

        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(8);
        private InputSystemManager _inputSystem;
        private EventSystem _pointerEventSystem;
        private PointerEventData _pointerEventData;
        private Vector2 _pointerPressScreenPosition;
        private Vector2 _previousPointerScreenPosition;
        private bool _wasPointerPressed;
        private bool _isPointerCandidate;
        private bool _isPointerDragging;
        private bool _waitForPointerRelease;
        private bool _waitForKeyboardNeutral;

        public bool IsPointerDragging => _isPointerDragging;
        // 선택기는 이 값이 true인 입력 주기의 클릭을 무시해 드래그 종료를 선택으로 오인하지 않는다.
        public bool WasDraggedThisPress { get; private set; }

        [Inject]
        public void Construct(InputSystemManager inputSystem)
        {
            _inputSystem = inputSystem;
        }

        private void Start()
        {
            if (inputCamera == null || cameraTracker == null || navigationPlaneOrigin == null)
            {
                Debug.LogError(
                    "[CameraNavigationController] Camera, CameraTracker, and navigation plane origin must be assigned.",
                    this);
                enabled = false;
                return;
            }

            cameraTracker.FocusChanged += OnFocusChanged;
            _inputSystem.OnMouseScrollInputChanged
                .Subscribe(this, (scroll, controller) =>
                {
                    if (controller.isActiveAndEnabled && scroll != 0f &&
                        !controller.IsPointerOverBlockingUi(controller._inputSystem.GetMousePosition()))
                    {
                        controller.cameraTracker.Zoom(Mathf.Exp(-Mathf.Sign(scroll) * controller.zoomStep));
                    }
                })
                .AddTo(destroyCancellationToken);
        }

        private void OnDestroy()
        {
            if (cameraTracker != null)
                cameraTracker.FocusChanged -= OnFocusChanged;
        }

        private void Update()
        {
            if (_inputSystem == null)
                return;

            cameraTracker.Rotate(
                _inputSystem.GetCameraRotateInput() * rotationSpeed * Time.unscaledDeltaTime);

            UpdatePointerNavigation();
            if (_isPointerDragging)
                return;

            UpdateKeyboardNavigation();
        }

        private void UpdateKeyboardNavigation()
        {
            Vector2 moveInput = _inputSystem.GetCameraMoveInput();
            if (_waitForKeyboardNeutral)
            {
                // 타깃 변경 당시 눌린 키가 즉시 포커스를 다시 끊지 않도록 중립 입력을 기다린다.
                if (moveInput.sqrMagnitude <= Mathf.Epsilon)
                    _waitForKeyboardNeutral = false;
                return;
            }

            if (moveInput.sqrMagnitude <= Mathf.Epsilon)
                return;

            Plane navigationPlane = CreateNavigationPlane();
            Vector3 right = Vector3.ProjectOnPlane(inputCamera.transform.right, navigationPlane.normal);
            Vector3 up = Vector3.ProjectOnPlane(inputCamera.transform.up, navigationPlane.normal);

            if (right.sqrMagnitude <= Mathf.Epsilon || up.sqrMagnitude <= Mathf.Epsilon)
                return;

            Vector3 worldDirection =
                right.normalized * moveInput.x +
                up.normalized * moveInput.y;

            if (worldDirection.sqrMagnitude > 1f)
                worldDirection.Normalize();

            cameraTracker.MoveManual(
                worldDirection * (keyboardPanSpeed * Time.unscaledDeltaTime));
        }

        private void UpdatePointerNavigation()
        {
            bool isPressed = _inputSystem.IsMouseLeftButtonPressed();
            Vector2 screenPosition = _inputSystem.GetMousePosition();

            if (_waitForPointerRelease)
            {
                if (!isPressed)
                    _waitForPointerRelease = false;

                _wasPointerPressed = isPressed;
                return;
            }

            if (isPressed && !_wasPointerPressed)
                BeginPointerGesture(screenPosition);
            else if (isPressed && _isPointerCandidate)
                UpdatePointerGesture(screenPosition);
            else if (!isPressed && _wasPointerPressed)
                EndPointerGesture();

            _wasPointerPressed = isPressed;
        }

        private void BeginPointerGesture(Vector2 screenPosition)
        {
            WasDraggedThisPress = false;
            _isPointerCandidate =
                !IsPointerOverBlockingUi(screenPosition) &&
                TryGetWorldPosition(screenPosition, out _);

            if (!_isPointerCandidate)
                return;

            _pointerPressScreenPosition = screenPosition;
            _previousPointerScreenPosition = screenPosition;
        }

        private void UpdatePointerGesture(Vector2 screenPosition)
        {
            Vector2 screenDelta = screenPosition - _previousPointerScreenPosition;

            if (!_isPointerDragging)
            {
                Vector2 totalDelta = screenPosition - _pointerPressScreenPosition;
                if (totalDelta.sqrMagnitude < pointerDragThreshold * pointerDragThreshold)
                {
                    _previousPointerScreenPosition = screenPosition;
                    return;
                }

                _isPointerDragging = true;
                WasDraggedThisPress = true;
                cameraTracker.BeginManualNavigation();
                screenDelta = totalDelta;
            }

            MovePointer(screenPosition, screenDelta);
            _previousPointerScreenPosition = screenPosition;
        }

        private void MovePointer(Vector2 screenPosition, Vector2 screenDelta)
        {
            if (screenDelta.sqrMagnitude <= Mathf.Epsilon)
                return;

            if (!TryGetWorldPosition(screenPosition, out Vector3 currentWorldPosition) ||
                !TryGetWorldPosition(
                    screenPosition - screenDelta,
                    out Vector3 previousWorldPosition))
            {
                return;
            }

            // 같은 프레임의 화면 이동량을 평면 좌표로 바꿔 Cinemachine 감쇠의 영향을 피한다.
            Vector3 worldDelta = previousWorldPosition - currentWorldPosition;
            cameraTracker.MoveManual(worldDelta);
        }

        private void EndPointerGesture()
        {
            _isPointerCandidate = false;
            _isPointerDragging = false;
        }

        private void OnFocusChanged()
        {
            _isPointerCandidate = false;
            _isPointerDragging = false;
            _waitForPointerRelease = true;
            _waitForKeyboardNeutral = true;
        }

        private bool IsPointerOverBlockingUi(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                return false;

            if (_pointerEventData == null || _pointerEventSystem != eventSystem)
            {
                _pointerEventSystem = eventSystem;
                _pointerEventData = new PointerEventData(eventSystem);
            }

            _pointerEventData.position = screenPosition;
            _uiRaycastResults.Clear();
            eventSystem.RaycastAll(_pointerEventData, _uiRaycastResults);

            // 물리 타깃은 드래그를 막지 않고 실제 UI 그래픽에서 시작한 입력만 제외한다.
            bool isBlockingUi = false;
            for (int i = 0; i < _uiRaycastResults.Count; i++)
            {
                if (_uiRaycastResults[i].module is GraphicRaycaster)
                {
                    isBlockingUi = true;
                    break;
                }
            }

            _uiRaycastResults.Clear();
            return isBlockingUi;
        }

        private bool TryGetWorldPosition(Vector2 screenPosition, out Vector3 worldPosition)
        {
            Ray ray = inputCamera.ScreenPointToRay(screenPosition);
            Plane navigationPlane = CreateNavigationPlane();
            if (!navigationPlane.Raycast(ray, out float enter))
            {
                worldPosition = default;
                return false;
            }

            worldPosition = ray.GetPoint(enter);
            return true;
        }

        private Plane CreateNavigationPlane()
        {
            Vector3 worldNormal = navigationPlaneOrigin.TransformDirection(
                navigationPlaneLocalNormal.normalized);
            return new Plane(worldNormal, navigationPlaneOrigin.position);
        }
    }
}
