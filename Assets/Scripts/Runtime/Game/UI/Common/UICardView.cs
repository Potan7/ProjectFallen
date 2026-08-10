using System;
using LitMotion;
using LitMotion.Extensions;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Runtime.Game.UI.Common
{
    public class UICardView : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IPointerExitHandler
    {
        [SerializeField] private Image cardImage;
        [SerializeField] private TextMeshProUGUI cardName;
        [SerializeField] private TextMeshProUGUI cardDescription;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Feedback")]
        [SerializeField] private float hoverLift = 35f;
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float transitionDuration = 0.15f;
        [SerializeField] private float fadeDuration = 0.2f;

        private Action<int> _onClicked;
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;
        private RectTransform _rectTransform;
        private Vector2 _layoutPosition;
        private float _layoutAngle;
        private int _layoutSiblingIndex;
        private bool _isHovered;
        private bool _isFading;
        private bool _hoverAnimationEnabled = true;
        private MotionHandle _positionMotion;
        private MotionHandle _rotationMotion;
        private MotionHandle _scaleMotion;
        private MotionHandle _fadeMotion;

        public CardData cardData;
        public int InstanceId { get; private set; }
        public string NamespaceId { get; private set; }

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
        }

        public void Setup(HandCard handCard, CardData card, Action<int> onClicked)
        {
            CancelMotions();
            _isHovered = false;
            _isFading = false;
            cardData = card;
            InstanceId = handCard.InstanceId;
            NamespaceId = handCard.NamespaceId;

            cardImage.sprite = card.cardImage;
            cardImage.color = Color.white;
            cardName.text = card.cardName;
            cardDescription.text = card.cardDescription;

            _onClicked = onClicked;
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            // 팬 배치 좌표가 손패 컨테이너의 중앙을 기준으로 동작하도록 앵커를 통일합니다.
            _rectTransform.anchorMin = Vector2.one * 0.5f;
            _rectTransform.anchorMax = Vector2.one * 0.5f;
            _rectTransform.localScale = Vector3.one;
            gameObject.SetActive(true);
        }

        public void Release()
        {
            CloseDetail();
            CancelMotions();
            gameObject.SetActive(false);
            _onClicked = null;
            cardData = null;
            InstanceId = 0;
            NamespaceId = null;
            _isHovered = false;
            _isFading = false;
            _hoverAnimationEnabled = true;
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            cardImage.color = Color.white;
            _rectTransform.localScale = Vector3.one;
        }

        public void SetVisible(bool visible)
        {
            if (_isFading)
                return;

            if (!visible)
                CloseDetail();

            gameObject.SetActive(visible);
            if (visible)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        public void SetLayout(Vector2 position, float angle, int siblingIndex, bool animate)
        {
            _layoutPosition = position;
            _layoutAngle = angle;
            _layoutSiblingIndex = siblingIndex;

            if (_isHovered || _isFading)
                return;

            transform.SetSiblingIndex(siblingIndex);
            if (animate)
            {
                AnimateVisuals(position, angle, Vector3.one);
                return;
            }

            CancelVisualMotions();
            _rectTransform.anchoredPosition = position;
            _rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
            _rectTransform.localScale = Vector3.one;
        }

        public void SetHoverAnimationEnabled(bool enabled)
        {
            _hoverAnimationEnabled = enabled;
        }

        public void SetUsable(bool usable)
        {
            cardImage.color = usable ? Color.white : Color.gray;
        }

        public void FadeOut(Action onComplete)
        {
            CloseDetail();
            _isFading = true;
            _onClicked = null;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            CancelVisualMotions();
            _fadeMotion.TryCancel();
            _fadeMotion = LMotion.Create(canvasGroup.alpha, 0f, fadeDuration)
                .WithOnComplete(onComplete)
                .BindToAlpha(canvasGroup)
                .AddTo(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_isFading)
                return;

            _isHovered = true;
            _onDetailRequested?.Invoke(cardData);
            if (!_hoverAnimationEnabled)
                return;

            transform.SetAsLastSibling();
            AnimateVisuals(
                _layoutPosition + Vector2.up * hoverLift,
                0f,
                Vector3.one * hoverScale);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            _onClicked?.Invoke(InstanceId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isFading)
                return;

            CloseDetail();
            if (!_hoverAnimationEnabled)
                return;

            transform.SetSiblingIndex(_layoutSiblingIndex);
            AnimateVisuals(_layoutPosition, _layoutAngle, Vector3.one);
        }

        public void SetDetailCallbacks(
            Action<CardData> onDetailRequested,
            Action<CardData> onDetailClosed)
        {
            _onDetailRequested = onDetailRequested;
            _onDetailClosed = onDetailClosed;
        }

        private void CloseDetail()
        {
            if (!_isHovered)
                return;

            _isHovered = false;
            _onDetailClosed?.Invoke(cardData);
        }

        private void AnimateVisuals(Vector2 position, float angle, Vector3 scale)
        {
            CancelVisualMotions();
            _positionMotion = LMotion.Create(
                    _rectTransform.anchoredPosition,
                    position,
                    transitionDuration)
                .BindToAnchoredPosition(_rectTransform)
                .AddTo(this);
            float currentAngle = _rectTransform.localEulerAngles.z;
            float targetAngle = currentAngle + Mathf.DeltaAngle(currentAngle, angle);
            _rotationMotion = LMotion.Create(
                    currentAngle,
                    targetAngle,
                    transitionDuration)
                .BindToLocalEulerAnglesZ(transform)
                .AddTo(this);
            _scaleMotion = LMotion.Create(
                    _rectTransform.localScale,
                    scale,
                    transitionDuration)
                .BindToLocalScale(transform)
                .AddTo(this);
        }

        private void CancelVisualMotions()
        {
            _positionMotion.TryCancel();
            _rotationMotion.TryCancel();
            _scaleMotion.TryCancel();
        }

        private void CancelMotions()
        {
            CancelVisualMotions();
            _fadeMotion.TryCancel();
        }
    }
}
