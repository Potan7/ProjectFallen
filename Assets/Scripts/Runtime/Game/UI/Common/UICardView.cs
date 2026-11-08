using System;
using LitMotion;
using LitMotion.Extensions;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Runtime.Game.UI.Common
{
    public class UICardView : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Image cardImage;
        [SerializeField] private TextMeshProUGUI cardName;
        [SerializeField] private TextMeshProUGUI cardDescription;
        [SerializeField] private Sprite[] categoryFronts;
        [SerializeField] private Sprite[] categoryBacks;
        [SerializeField] private Image artworkImage;
        [SerializeField] private TextMeshProUGUI artworkPlaceholder;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform dragArrowLine;
        [SerializeField] private RectTransform dragArrowHead;
        [SerializeField] private Image dragArrowLineImage;
        [SerializeField] private Image dragArrowHeadImage;
        [SerializeField] private Image dragArrowHeadSideImage;

        [Header("Feedback")]
        [SerializeField] private float hoverLift = 35f;
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float dragScale = 0.85f;
        [SerializeField] private float transitionDuration = 0.15f;

        private Action<int> _onClicked;
        private Action<UICardView, PointerEventData> _onBeginDrag;
        private Action<UICardView, PointerEventData> _onDrag;
        private Action<UICardView, PointerEventData> _onEndDrag;
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;
        private RectTransform _rectTransform;
        private Vector2 _layoutPosition;
        private float _layoutAngle;
        private int _layoutSiblingIndex;
        private bool _isHovered;
        private bool _isDetailOpen;
        private bool _isFading;
        private bool _hoverAnimationEnabled = true;
        private bool _isDragging;
        private bool _isFaceDown;
        private MotionHandle _positionMotion;
        private MotionHandle _rotationMotion;
        private MotionHandle _scaleMotion;
        private MotionHandle _fadeMotion;
        private MotionHandle _drawMotion;
        private bool _isDrawing;

        public struct DrawOrigin
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
            public Vector2 Size;
        }

        public DrawOrigin CaptureDrawOrigin() => new()
        {
            Position = transform.position,
            Rotation = transform.rotation,
            Scale = transform.lossyScale,
            Size = _rectTransform.rect.size
        };

        public void HoldForDraw()
        {
            CloseDetail();
            CancelMotions();
            _isDrawing = true;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        public void AnimateDraw(DrawOrigin origin, float duration, float delay = 0f, Action onComplete = null)
        {
            HoldForDraw();
            canvasGroup.alpha = delay > 0f ? 0f : 1f;
            _rectTransform.position = origin.Position;
            _rectTransform.rotation = origin.Rotation;
            Vector3 parentScale = transform.parent.lossyScale;
            Vector3 startScale = new(origin.Scale.x / parentScale.x,
                origin.Scale.y / parentScale.y, origin.Scale.z / parentScale.z);
            if (origin.Size.x > 0f && origin.Size.y > 0f)
            {
                startScale.x *= origin.Size.x / _rectTransform.rect.width;
                startScale.y *= origin.Size.y / _rectTransform.rect.height;
            }
            _rectTransform.localScale = startScale;
            Vector2 start = _rectTransform.anchoredPosition;
            Quaternion startRotation = _rectTransform.localRotation;
            float arcHeight = Mathf.Clamp(Vector2.Distance(start, _layoutPosition) * 0.18f, 45f, 140f);
            // 매 프레임 최신 손패 배치를 향하므로 연속 드로우 중에도 제자리로 도착합니다.
            _drawMotion = LMotion.Create(0f, 1f, duration)
                .WithDelay(delay)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .WithOnComplete(() =>
                {
                    _isDrawing = false;
                    canvasGroup.alpha = 1f;
                    canvasGroup.blocksRaycasts = true;
                    canvasGroup.interactable = true;
                    SetLayout(_layoutPosition, _layoutAngle, _layoutSiblingIndex, false);
                    onComplete?.Invoke();
                })
                .Bind(t =>
                {
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    _rectTransform.anchoredPosition = Vector2.Lerp(start, _layoutPosition, eased)
                        + Vector2.up * (4f * eased * (1f - eased) * arcHeight);
                    _rectTransform.localRotation = Quaternion.Slerp(startRotation,
                        Quaternion.Euler(0f, 0f, _layoutAngle), eased);
                    _rectTransform.localScale = Vector3.Lerp(startScale, Vector3.one, eased)
                        * (1f + Mathf.Sin(t * Mathf.PI) * 0.06f);
                    if (delay > 0f)
                        canvasGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.12f));
                }).AddTo(this);
        }

        public CardData cardData;
        public int InstanceId { get; private set; }
        public string NamespaceId { get; private set; }
        public bool IsDragging => _isDragging;
        public bool IsDetailOpen => _isDetailOpen;

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
        }

        public void Setup(HandCard handCard, CardData card, Action<int> onClicked)
        {
            // Inspector에서 비활성으로 둔 확대 카드는 Awake 전에 설정될 수 있습니다.
            _rectTransform = (RectTransform)transform;
            CancelMotions();
            _isHovered = false;
            _isDetailOpen = false;
            _isFading = false;
            _isDragging = false;
            _isFaceDown = false;
            cardData = card;
            InstanceId = handCard.InstanceId;
            NamespaceId = handCard.NamespaceId;

            cardImage.sprite = categoryFronts[(int)card.cardType];
            cardImage.color = Color.white;
            artworkImage.sprite = card.cardImage;
            artworkImage.gameObject.SetActive(card.cardImage != null);
            artworkPlaceholder.text = card.cardName + "\n<size=60%>임시 이미지</size>";
            artworkPlaceholder.gameObject.SetActive(card.cardImage == null);
            cardName.gameObject.SetActive(true);
            cardDescription.gameObject.SetActive(true);
            cardName.text = card.cardName;
            cardDescription.text = card.cardDescription;
            cardName.color = cardDescription.color = new Color(0.095f, 0.135f, 0.18f);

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

        public void SetupTileAnnouncement(string title, string description, Color color)
        {
            Release();
            _hoverAnimationEnabled = false;
            _rectTransform.anchorMin = Vector2.one * 0.5f;
            _rectTransform.anchorMax = Vector2.one * 0.5f;
            // 슬롯 설명과 같은 어두운 카드 테마에 타일 색상만 강조합니다.
            cardName.gameObject.SetActive(true);
            cardDescription.gameObject.SetActive(true);
            string accent = ColorUtility.ToHtmlStringRGB(Color.Lerp(color, Color.white, 0.3f));
            cardName.text = $"<color=#{accent}><b>{title}</b></color>";
            cardDescription.text = description;
            cardDescription.color = new Color(0.94f, 0.96f, 1f);
            artworkImage.gameObject.SetActive(false);
            artworkPlaceholder.gameObject.SetActive(false);
            cardImage.sprite = null;
            cardImage.color = new Color(0.055f, 0.075f, 0.12f, 0.97f);
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            gameObject.SetActive(true);
        }

        public void Release()
        {
            // 비활성 안내 뷰는 Awake보다 먼저 초기화/반납될 수 있습니다.
            _rectTransform = (RectTransform)transform;
            CloseDetail();
            CancelMotions();
            gameObject.SetActive(false);
            _onClicked = null;
            _onBeginDrag = null;
            _onDrag = null;
            _onEndDrag = null;
            cardData = null;
            InstanceId = 0;
            NamespaceId = null;
            _isHovered = false;
            _isDetailOpen = false;
            _isFading = false;
            _isDragging = false;
            _isFaceDown = false;
            _hoverAnimationEnabled = true;
            SetDragFeedback(false, default, 0f);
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

            if (_isHovered || _isFading || _isDragging || _isDrawing)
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
            cardImage.color = usable
                ? Color.white
                : Color.gray;
        }

        public void SetFaceDown(bool faceDown)
        {
            if (faceDown)
                CloseDetail();
            _isFaceDown = faceDown;
            cardName.gameObject.SetActive(!faceDown);
            cardDescription.gameObject.SetActive(!faceDown);
            artworkImage.gameObject.SetActive(!faceDown && cardData.cardImage != null);
            artworkPlaceholder.gameObject.SetActive(!faceDown && cardData.cardImage == null);
            cardImage.sprite = faceDown
                ? categoryBacks[(int)cardData.cardType]
                : categoryFronts[(int)cardData.cardType];
            cardImage.color = Color.white;
        }

        public void SetPlacementBack(Image target)
        {
            SetFaceDown(true);
            if (target == null)
                return;

            cardImage.sprite = target.sprite;
            cardImage.color = target.color;
        }

        public void AnimateRemoval(Vector3 destination, float duration, bool shrink, Action onComplete)
        {
            CancelMotions();
            CloseDetail();
            _isFading = true;
            _isDragging = false;
            _onClicked = null;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            SetDragFeedback(false, default, 0f);
            transform.SetAsLastSibling();
            Vector3 start = transform.position;
            Vector3 startScale = transform.localScale;
            float startAlpha = canvasGroup.alpha;
            _fadeMotion = LMotion.Create(0f, 1f, duration)
                .WithOnComplete(onComplete)
                .Bind(t =>
                {
                    float eased = t * t * (3f - 2f * t);
                    transform.position = Vector3.Lerp(start, destination, eased);
                    if (shrink)
                        transform.localScale = Vector3.Lerp(startScale, startScale * 0.35f, eased);
                    // 도착 방향을 읽을 수 있도록 이동 초반에는 카드를 유지합니다.
                    canvasGroup.alpha = startAlpha * (1f - Mathf.InverseLerp(0.25f, 1f, t));
                })
                .AddTo(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_isFading || _isDrawing || !_hoverAnimationEnabled)
                return;

            _isHovered = true;
            transform.SetAsLastSibling();
            AnimateVisuals(
                _layoutPosition + Vector2.up * hoverLift,
                0f,
                Vector3.one * hoverScale);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_isDragging || _isDrawing || _isFading)
                return;

            if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (_isFaceDown || cardData == null)
                    return;

                if (_isDetailOpen)
                {
                    CloseDetail();
                    return;
                }

                _isDetailOpen = true;
                _onDetailRequested?.Invoke(cardData);
            }
            else if (eventData.button == PointerEventData.InputButton.Left)
            {
                _onClicked?.Invoke(InstanceId);
            }
        }

        public void SetDragCallbacks(
            Action<UICardView, PointerEventData> onBeginDrag,
            Action<UICardView, PointerEventData> onDrag,
            Action<UICardView, PointerEventData> onEndDrag)
        {
            _onBeginDrag = onBeginDrag;
            _onDrag = onDrag;
            _onEndDrag = onEndDrag;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_isFading || _isDrawing || _onBeginDrag == null || eventData.button != PointerEventData.InputButton.Left)
                return;

            CloseDetail();
            CancelVisualMotions();
            _isDragging = true;
            canvasGroup.blocksRaycasts = false;
            transform.SetAsLastSibling();
            _rectTransform.localEulerAngles = Vector3.zero;
            _rectTransform.localScale = Vector3.one * dragScale;
            _onBeginDrag?.Invoke(this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_isDragging)
                _onDrag?.Invoke(this, eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_isDragging)
                return;

            _isDragging = false;
            canvasGroup.blocksRaycasts = true;
            SetDragFeedback(false, default, 0f);
            _onEndDrag?.Invoke(this, eventData);
        }

        public void SetDragPosition(Vector2 screenPosition, Camera eventCamera)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)_rectTransform.parent,
                    screenPosition,
                    eventCamera,
                    out Vector2 localPosition))
            {
                _rectTransform.anchoredPosition = localPosition;
            }
        }

        public void SetDragFeedback(bool visible, Vector2 targetScreenPosition, float progress)
        {
            if (dragArrowLine == null || dragArrowHead == null)
                return;

            dragArrowLine.gameObject.SetActive(visible);
            dragArrowHead.gameObject.SetActive(visible);
            if (!visible)
                return;

            RectTransform parent = (RectTransform)_rectTransform.parent;
            Camera camera = parent.GetComponentInParent<Canvas>()?.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent,
                targetScreenPosition,
                camera,
                out Vector2 target);

            Vector2 direction = target - _rectTransform.anchoredPosition;
            float length = direction.magnitude;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            dragArrowLine.anchoredPosition = direction * 0.5f;
            dragArrowLine.sizeDelta = new Vector2(Mathf.Max(0f, length - 24f), 8f);
            dragArrowLine.localEulerAngles = new Vector3(0f, 0f, angle);
            dragArrowHead.anchoredPosition = direction;
            dragArrowHead.localEulerAngles = new Vector3(0f, 0f, angle);
            Color color = Color.Lerp(new Color(1f, 0.75f, 0.15f, 0.65f), Color.green, progress);
            if (dragArrowLineImage != null)
                dragArrowLineImage.color = color;
            if (dragArrowHeadImage != null)
                dragArrowHeadImage.color = color;
            if (dragArrowHeadSideImage != null)
                dragArrowHeadSideImage.color = color;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isFading || _isDragging || _isDrawing)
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
            _isHovered = false;
            if (!_isDetailOpen)
                return;

            _isDetailOpen = false;
            _onDetailClosed?.Invoke(cardData);
        }

        private void OnDisable()
        {
            CloseDetail();
        }

        private void Update()
        {
            // 확대창과 원본 카드의 상태를 함께 닫아 연출의 퇴장 대기가 풀리게 합니다.
            if (_isDetailOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseDetail();
        }

        public void FinishDragVisuals()
        {
            canvasGroup.blocksRaycasts = true;
            SetDragFeedback(false, default, 0f);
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
            _drawMotion.TryCancel();
            _isDrawing = false;
            CancelVisualMotions();
            _fadeMotion.TryCancel();
        }
    }
}
