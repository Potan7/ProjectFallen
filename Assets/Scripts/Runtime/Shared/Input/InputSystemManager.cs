using System;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Runtime.Shared.Input
{
    public class InputSystemManager : IDisposable
    {
        private readonly InputSystem_Actions _inputActions;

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

        private readonly ReactiveProperty<bool> _isRightButtonPressed = new ReactiveProperty<bool>();
        public ReadOnlyReactiveProperty<bool> OnMouseRightButtonChanged => _isRightButtonPressed;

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

            _inputActions.Enable();
        }

        private void OnPointPerformed(InputAction.CallbackContext ctx) 
            => _mousePosition.Value = ctx.ReadValue<Vector2>();

        private void OnScrollWheelPerformed(InputAction.CallbackContext ctx) 
            => _mouseScrollSubject.OnNext(ctx.ReadValue<Vector2>().y);

        private void OnLeftClickPerformed(InputAction.CallbackContext ctx) => _isLeftButtonPressed.Value = true;
        private void OnLeftClickCanceled(InputAction.CallbackContext ctx) => _isLeftButtonPressed.Value = false;

        private void OnRightClickPerformed(InputAction.CallbackContext ctx) => _isRightButtonPressed.Value = true;
        private void OnRightClickCanceled(InputAction.CallbackContext ctx) => _isRightButtonPressed.Value = false;

        public void Dispose()
        {
            if (_inputActions != null)
            {
                _inputActions.UI.Point.performed -= OnPointPerformed;
                _inputActions.UI.ScrollWheel.performed -= OnScrollWheelPerformed;
                
                _inputActions.UI.Click.performed -= OnLeftClickPerformed;
                _inputActions.UI.Click.canceled -= OnLeftClickCanceled;
                
                _inputActions.UI.RightClick.performed -= OnRightClickPerformed;
                _inputActions.UI.RightClick.canceled -= OnRightClickCanceled;

                _inputActions.Disable();
                _inputActions.Dispose();
            }

            // Subject 완료 통지 후 해제
            _mouseScrollSubject.OnCompleted();
            _mouseScrollSubject.Dispose();

            _mousePosition.Dispose();
            _isLeftButtonPressed.Dispose();
            _isRightButtonPressed.Dispose();
        }
    }
}