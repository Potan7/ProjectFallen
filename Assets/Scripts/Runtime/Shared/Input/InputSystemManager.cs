using System;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Runtime.Shared.Input
{
    public class InputSystemManager : IDisposable
    {
        private readonly InputSystem_Actions _inputActions;
        private bool _keyboardDisabled;

        // 마우스 위치: 상태(State)이므로 ReactiveProperty & getter 제공
        private readonly ReactiveProperty<Vector2> _mousePosition = new ReactiveProperty<Vector2>();
        public ReadOnlyReactiveProperty<Vector2> OnMousePositionChanged => _mousePosition;
        public Vector2 GetMousePosition() => _mousePosition.Value;

        // 스크롤: 단발성 이벤트(Event)이므로 Subject 사용
        private readonly Subject<float> _mouseScrollSubject = new Subject<float>();
        public Observable<float> OnMouseScrollInputChanged => _mouseScrollSubject;

        // 좌/우 클릭: 상태(State)로 관리하면 '현재 누르고 있는지' 여부 파악도 쉬움
        private readonly ReactiveProperty<bool> _isLeftButtonPressed = new ReactiveProperty<bool>();
        public ReadOnlyReactiveProperty<bool> OnMouseLeftButtonChanged => _isLeftButtonPressed;
        public bool IsMouseLeftButtonPressed() => _isLeftButtonPressed.Value;

        private readonly ReactiveProperty<bool> _isRightButtonPressed = new ReactiveProperty<bool>();
        public ReadOnlyReactiveProperty<bool> OnMouseRightButtonChanged => _isRightButtonPressed;

        // 카메라 이동: Player.Move 액션의 방향키/WASD 입력 상태
        private readonly ReactiveProperty<Vector2> _cameraMoveInput = new ReactiveProperty<Vector2>();
        public ReadOnlyReactiveProperty<Vector2> OnCameraMoveInputChanged => _cameraMoveInput;
        public Vector2 GetCameraMoveInput() => _cameraMoveInput.Value;
        public float GetCameraRotateInput() => _inputActions.Player.Rotate.ReadValue<float>();
        public bool IsMouseRightButtonPressed() => _isRightButtonPressed.Value;

        private readonly Subject<Unit> _menuPressed = new();
        public Observable<Unit> OnMenuPressed => _menuPressed;
        private readonly Subject<Unit> _chatPressed = new();
        public Observable<Unit> OnChatPressed => _chatPressed;
        public bool IsChatInputActive { get; private set; }
        private bool _inputEnabled = true;


        public InputSystemManager()
        {
            _inputActions = new InputSystem_Actions();

            // 콜백 바인딩
            _inputActions.UI.Point.performed += OnPointPerformed;
            _inputActions.UI.ScrollWheel.performed += OnScrollWheelPerformed;
            
            _inputActions.UI.Click.performed += OnLeftClickPerformed;
            _inputActions.UI.Click.canceled += OnLeftClickCanceled;
            
            _inputActions.UI.RightClick.performed += OnRightClickPerformed;
            _inputActions.UI.RightClick.canceled += OnRightClickCanceled;

            _inputActions.Player.Move.performed += OnCameraMovePerformed;
            _inputActions.Player.Move.canceled += OnCameraMoveCanceled;
            _inputActions.Player.Menu.performed += OnMenuPerformed;
            _inputActions.Player.Chat.performed += OnChatPerformed;

            _inputActions.Enable();
        }

        private void OnPointPerformed(InputAction.CallbackContext ctx) 
            => _mousePosition.Value = ctx.ReadValue<Vector2>();

        private void OnScrollWheelPerformed(InputAction.CallbackContext ctx) 
            => _mouseScrollSubject.OnNext(ctx.ReadValue<Vector2>().y);

        // PassThrough 버튼은 누름과 해제 모두 performed로 오므로 현재 값을 직접 읽는다.
        private void OnLeftClickPerformed(InputAction.CallbackContext ctx)
            => _isLeftButtonPressed.Value = ctx.ReadValueAsButton();
        private void OnLeftClickCanceled(InputAction.CallbackContext ctx) => _isLeftButtonPressed.Value = false;

        private void OnRightClickPerformed(InputAction.CallbackContext ctx)
            => _isRightButtonPressed.Value = ctx.ReadValueAsButton();
        private void OnRightClickCanceled(InputAction.CallbackContext ctx) => _isRightButtonPressed.Value = false;

        private void OnCameraMovePerformed(InputAction.CallbackContext ctx)
            => _cameraMoveInput.Value = ctx.ReadValue<Vector2>();

        private void OnCameraMoveCanceled(InputAction.CallbackContext ctx)
            => _cameraMoveInput.Value = Vector2.zero;

        private void OnMenuPerformed(InputAction.CallbackContext ctx)
            => _menuPressed.OnNext(Unit.Default);

        private void OnChatPerformed(InputAction.CallbackContext ctx)
            => _chatPressed.OnNext(Unit.Default);

        public void SetChatInputActive(bool active)
        {
            IsChatInputActive = active;
            // 텍스트 입력과 ESC를 위해 키보드 장치와 UI 액션은 유지합니다.
            if (active)
            {
                _inputActions.Player.Disable();
                _cameraMoveInput.Value = Vector2.zero;
            }
            else if (_inputEnabled)
                _inputActions.Player.Enable();
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (enabled)
            {
                if (_keyboardDisabled && Keyboard.current != null)
                    InputSystem.EnableDevice(Keyboard.current);
                _keyboardDisabled = false;
                _inputActions.Enable();
                if (IsChatInputActive)
                    _inputActions.Player.Disable();
                return;
            }

            _inputActions.Disable();
            _isLeftButtonPressed.Value = false;
            _isRightButtonPressed.Value = false;
            _cameraMoveInput.Value = Vector2.zero;

            if (Keyboard.current != null && Keyboard.current.enabled)
            {
                InputSystem.DisableDevice(Keyboard.current);
                _keyboardDisabled = true;
            }
        }

        public void Dispose()
        {
            SetInputEnabled(true);
            if (_inputActions != null)
            {
                _inputActions.UI.Point.performed -= OnPointPerformed;
                _inputActions.UI.ScrollWheel.performed -= OnScrollWheelPerformed;
                
                _inputActions.UI.Click.performed -= OnLeftClickPerformed;
                _inputActions.UI.Click.canceled -= OnLeftClickCanceled;
                
                _inputActions.UI.RightClick.performed -= OnRightClickPerformed;
                _inputActions.UI.RightClick.canceled -= OnRightClickCanceled;

                _inputActions.Player.Move.performed -= OnCameraMovePerformed;
                _inputActions.Player.Move.canceled -= OnCameraMoveCanceled;
                _inputActions.Player.Menu.performed -= OnMenuPerformed;
                _inputActions.Player.Chat.performed -= OnChatPerformed;

                _inputActions.Disable();
                _inputActions.Dispose();
            }

            // Subject 완료 통지 후 해제
            _mouseScrollSubject.OnCompleted();
            _mouseScrollSubject.Dispose();

            _mousePosition.Dispose();
            _isLeftButtonPressed.Dispose();
            _isRightButtonPressed.Dispose();
            _cameraMoveInput.Dispose();
            _menuPressed.Dispose();
            _chatPressed.Dispose();
        }
    }
}
