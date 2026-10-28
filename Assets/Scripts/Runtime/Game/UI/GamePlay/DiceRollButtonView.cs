using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class DiceRollButtonView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private RectTransform visualRoot;
        [SerializeField] private RectTransform dieIcon;
        [SerializeField] private CanvasGroup glow;

        private bool _hovered;
        private bool _pressed;
        private float _elapsed;

        private void OnEnable()
        {
            _hovered = false;
            _pressed = false;
            _elapsed = 0f;
            visualRoot.localScale = Vector3.one * 0.96f;
            dieIcon.localRotation = Quaternion.Euler(0f, 0f, -8f);
            glow.alpha = 0.2f;
        }

        private void Update()
        {
            // 멈춤·배속 중에도 UI 반응 속도는 일정하게 유지합니다.
            _elapsed += Time.unscaledDeltaTime;
            bool available = button.IsInteractable();
            bool hovered = available && _hovered;
            bool pressed = available && _pressed;
            float blend = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            float scale = pressed ? 0.94f : hovered ? 1.055f : 1f;
            visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, Vector3.one * scale, blend);
            dieIcon.localRotation = Quaternion.Slerp(dieIcon.localRotation,
                Quaternion.Euler(0f, 0f, pressed ? 2f : hovered ? -18f : -8f), blend);
            float pulse = 0.2f + 0.12f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 2.5f));
            glow.alpha = Mathf.Lerp(glow.alpha, available ? hovered ? 0.65f : pulse : 0f, blend);
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            _pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && button.IsInteractable())
                _pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                _pressed = false;
        }
    }
}
