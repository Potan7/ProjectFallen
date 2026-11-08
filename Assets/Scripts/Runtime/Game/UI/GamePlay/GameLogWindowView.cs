using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Runtime.Game.UI.Common;
using Runtime.Game.Card;
using System.Collections.Generic;
using System;
using System.Text;
using LitMotion;
using LitMotion.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class GameLogWindowView : MonoBehaviour
    {
        private const string EmptyMessage = "아직 기록된 행동이 없습니다.";
        private const int MaxMiniCardLogs = 5;
        private const float MiniCardWidth = 58f;
        private const float MiniCardHeight = 78f;
        private const float MiniCardSpacing = 8f;
        private static readonly CardData ConcealedLogCard = new()
        {
            namespaceId = "concealed",
            cardName = "비밀 카드 시전",
            cardDescription = "내용은 공개되지 않습니다.",
        };

        private readonly struct MiniCardLogEntry
        {
            public readonly CardData Card;
            public readonly string UsageSummary;
            public readonly bool HasCaster;
            public readonly bool HasTarget;
            public readonly bool IsConcealed;
            public readonly Sprite CasterSprite;
            public readonly Color CasterColor;
            public readonly Sprite TargetSprite;
            public readonly Color TargetColor;

            public MiniCardLogEntry(CardData card, string usageSummary, Image caster, Image target, bool isConcealed)
            {
                Card = card;
                UsageSummary = usageSummary;
                // 프로필이 사라져도 지난 로그는 당시의 이미지와 색상을 유지합니다.
                HasCaster = caster != null;
                HasTarget = HasCaster && target != null && !isConcealed;
                IsConcealed = isConcealed;
                CasterSprite = caster != null ? caster.sprite : null;
                CasterColor = caster != null ? caster.color : Color.white;
                TargetSprite = target != null ? target.sprite : null;
                TargetColor = target != null ? target.color : Color.white;
            }
        }

        private sealed class MiniCardLogSlotView : MonoBehaviour,
            IPointerEnterHandler,
            IPointerExitHandler,
            IPointerClickHandler
        {
            private GameLogWindowView _owner;
            private int _slotIndex;
            private RectTransform _rectTransform;
            private Image _borderImage;
            private Image _artworkImage;
            private TextMeshProUGUI _fallbackText;
            private TextMeshProUGUI _latestLabel;
            private MotionHandle _posMotion;
            private MotionHandle _scaleMotion;

            public RectTransform RectTransform => _rectTransform;

            public void Initialize(
                GameLogWindowView owner,
                int slotIndex,
                RectTransform rectTransform,
                Image borderImage,
                Image artworkImage,
                TextMeshProUGUI fallbackText,
                TextMeshProUGUI latestLabel)
            {
                _owner = owner;
                _slotIndex = slotIndex;
                _rectTransform = rectTransform;
                _borderImage = borderImage;
                _artworkImage = artworkImage;
                _fallbackText = fallbackText;
                _latestLabel = latestLabel;
            }

            public void Bind(CardData card, bool isLatest = false, bool isConcealed = false)
            {
                if (card == null)
                {
                    gameObject.SetActive(false);
                    return;
                }

                gameObject.SetActive(true);
                _borderImage.color = isConcealed ? new Color(0.55f, 0.59f, 0.66f) : GetBorderColor(card.cardType);
                _latestLabel.gameObject.SetActive(isLatest);

                bool hasSprite = card.cardImage != null;
                _artworkImage.sprite = card.cardImage;
                _artworkImage.gameObject.SetActive(hasSprite);
                _fallbackText.text = card.cardName ?? "";
                _fallbackText.gameObject.SetActive(!hasSprite);
            }

            public void AnimateHover(Vector2 targetPos, float targetScale)
            {
                _posMotion.TryCancel();
                _scaleMotion.TryCancel();
                _posMotion = LMotion.Create(_rectTransform.anchoredPosition, targetPos, 0.12f)
                    .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .WithEase(Ease.OutCubic)
                    .BindToAnchoredPosition(_rectTransform)
                    .AddTo(this);
                _scaleMotion = LMotion.Create(_rectTransform.localScale, Vector3.one * targetScale, 0.12f)
                    .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .WithEase(Ease.OutCubic)
                    .BindToLocalScale(_rectTransform)
                    .AddTo(this);
            }

            public void ResetTransformImmediate(Vector2 basePos)
            {
                _posMotion.TryCancel();
                _scaleMotion.TryCancel();
                _rectTransform.anchoredPosition = basePos;
                _rectTransform.localScale = Vector3.one;
            }

            public void OnPointerEnter(PointerEventData eventData) =>
                _owner?.HandleSlotPointerEnter(_slotIndex);

            public void OnPointerExit(PointerEventData eventData) =>
                _owner?.HandleSlotPointerExit(_slotIndex);

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Right)
                    _owner?.HandleSlotRightClick(_slotIndex);
            }

            private static Color GetBorderColor(CardType cardType) => cardType switch
            {
                CardType.Counter => new Color(0.95f, 0.78f, 0.32f, 0.96f),
                CardType.Trap => new Color(0.94f, 0.45f, 0.48f, 0.96f),
                _ => new Color(0.52f, 0.76f, 0.98f, 0.96f),
            };
        }


        [SerializeField] private Button openButton;
        [SerializeField] private GameObject window;
        [SerializeField] private Button closeButton;
        [SerializeField] private TextMeshProUGUI logText;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform panel;
        [SerializeField] private CanvasGroup windowGroup;
        [SerializeField] private TextMeshProUGUI recordCountText;
        [SerializeField] private Button latestButton;
        [SerializeField] private TextMeshProUGUI latestButtonText;

        [Header("Main Log Hover")]
        [SerializeField] private RectTransform hoverParticipants;
        [SerializeField] private Image hoverCasterImage;
        [SerializeField] private Image hoverTargetImage;
        [SerializeField] private GameObject hoverTargetArrow;

        private readonly StringBuilder _logBuilder = new();
        private readonly List<MiniCardLogEntry> _miniCardLogs = new();
        private readonly List<MiniCardLogSlotView> _miniCardSlots = new();
        private GameObject _miniCardLogRoot;
        private UICardView _cardViewPrefab;
        private UICardView _hoverPreviewCard;
        private MotionHandle _hoverPreviewPosMotion;
        private MotionHandle _hoverPreviewScaleMotion;
        private int _hoveredSlotIndex = -1;
        private int _detailOpenSlotIndex = -1;
        private Action<CardData, string> _onDetailRequested;
        private Action<CardData> _onDetailClosed;
        private int _recordCount;
        private int _unreadCount;
        private MotionHandle _openMotion;

        private bool IsAtLatest => scrollRect.content.rect.height <= scrollRect.viewport.rect.height + 1f ||
            scrollRect.verticalNormalizedPosition <= 0.02f;

        private void Awake()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            latestButton.onClick.AddListener(ScrollToLatest);
            scrollRect.onValueChanged.AddListener(OnScrollChanged);
            window.SetActive(false);
            logText.richText = true;
            logText.SetText($"<color=#8D9BB2>{EmptyMessage}</color>");
            recordCountText.SetText("기록 0개");
            latestButton.gameObject.SetActive(false);
            EnsureMiniCardLogWidget();
        }

        public void ConfigureMiniCardLog(
            UICardView cardViewPrefab,
            Action<CardData, string> onDetailRequested,
            Action<CardData> onDetailClosed)
        {
            _cardViewPrefab = cardViewPrefab;
            _onDetailRequested = onDetailRequested;
            _onDetailClosed = onDetailClosed;
            EnsureMiniCardLogWidget();
            RefreshMiniCardSlots();
        }

        public void AppendCardLog(CardData card, string usageSummary = null, Image caster = null, Image target = null, bool isConcealed = false)
        {
            // 비공개 로그에는 원본 카드나 숨겨진 대상의 이미지를 보관하지 않습니다.
            if (isConcealed)
            {
                card = ConcealedLogCard;
                target = null;
            }
            if (card == null || string.IsNullOrEmpty(card.namespaceId) || card.namespaceId == "concealed" && !isConcealed)
                return;

            EnsureMiniCardLogWidget();
            // 슬롯이 이동하기 전에 기존 카드로 확대창을 닫습니다.
            if (_miniCardLogs.Count == MaxMiniCardLogs && _detailOpenSlotIndex >= 0)
            {
                _onDetailClosed?.Invoke(_miniCardLogs[_detailOpenSlotIndex].Card);
                _detailOpenSlotIndex = -1;
            }
            _miniCardLogs.Add(new MiniCardLogEntry(card, usageSummary, caster, target, isConcealed));
            while (_miniCardLogs.Count > MaxMiniCardLogs)
                _miniCardLogs.RemoveAt(0);

            RefreshMiniCardSlots();
        }

        public void Append(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            bool followLatest = window.activeInHierarchy && IsAtLatest;
            if (_recordCount > 0)
                _logBuilder.AppendLine().AppendLine();

            _recordCount++;
            AppendFormatted(message);
            logText.SetText(_logBuilder);
            recordCountText.SetText($"기록 {_recordCount}개");
            if (followLatest)
                ScrollToLatest();
            else
            {
                _unreadCount++;
                UpdateLatestButton();
            }
        }

        public void Open()
        {
            HideMiniCardHoverAndDetail();
            _openMotion.TryCancel();
            transform.SetAsLastSibling();
            window.SetActive(true);
            ScrollToLatest();
            windowGroup.alpha = 0f;
            panel.localScale = Vector3.one * 0.97f;
            _openMotion = LMotion.Create(0f, 1f, 0.18f)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .WithEase(Ease.OutCubic)
                .Bind(t =>
                {
                    windowGroup.alpha = t;
                    panel.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, t);
                }).AddTo(this);
        }

        public bool TryClose()
        {
            if (!window.activeSelf) return false;
            Close();
            return true;
        }

        private void Close()
        {
            _openMotion.TryCancel();
            window.SetActive(false);
            windowGroup.alpha = 1f;
            panel.localScale = Vector3.one;
        }

        private void ScrollToLatest()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
            Canvas.ForceUpdateCanvases();
            scrollRect.StopMovement();
            scrollRect.verticalNormalizedPosition = 0f;
            _unreadCount = 0;
            UpdateLatestButton();
        }

        private void OnScrollChanged(Vector2 position)
        {
            if (IsAtLatest) _unreadCount = 0;
            UpdateLatestButton();
        }

        private void UpdateLatestButton()
        {
            latestButton.gameObject.SetActive(window.activeInHierarchy && !IsAtLatest);
            latestButtonText.SetText(_unreadCount > 0 ? $"새 기록 {_unreadCount}개 · 최신으로" : "최신 기록으로");
        }

        private void AppendFormatted(string message)
        {
            int end = message.StartsWith("[") ? message.IndexOf(']') : -1;
            string category = end > 0 ? message.Substring(1, end - 1) : "기록";
            string body = end > 0 ? message.Substring(end + 1).TrimStart() : message;
            string color = category switch
            {
                "턴 시작" or "게임 종료" => "EACB88",
                "주사위" => "7DDDD4",
                "카드 사용" or "카드 획득" or "카드 버림" => "9BBEFF",
                "함정 설치" or "함정 발동" or "함정 소멸" => "F0A1A1",
                "이동" or "순간이동" or "밀려남" => "B9B6EF",
                _ => "ADB9CE",
            };
            _logBuilder.Append("<size=78%><color=#").Append(color).Append("><b>")
                .Append(EscapeMarkup(category)).Append("</b></color>  <color=#71829D>· ")
                .Append(_recordCount.ToString("D3")).Append("</color></size>\n")
                .Append(EscapeMarkup(body));
        }

        private void EnsureMiniCardLogWidget()
        {
            if (_miniCardLogRoot != null)
                return;

            Transform existing = transform.Find("MiniCardHistory");
            if (existing != null)
                Destroy(existing.gameObject);

            var miniObj = new GameObject("MiniCardHistory", typeof(RectTransform));
            miniObj.layer = gameObject.layer;
            var miniRect = (RectTransform)miniObj.transform;
            miniRect.SetParent(transform, false);
            miniRect.SetSiblingIndex(0);
            miniRect.anchorMin = Vector2.zero;
            miniRect.anchorMax = Vector2.zero;
            miniRect.pivot = Vector2.zero;
            miniRect.anchoredPosition = new Vector2(28f, 82f);
            float totalWidth = MaxMiniCardLogs * MiniCardWidth + (MaxMiniCardLogs - 1) * MiniCardSpacing;
            miniRect.sizeDelta = new Vector2(totalWidth, MiniCardHeight);

            TMP_FontAsset font = logText != null ? logText.font : null;
            _miniCardSlots.Clear();
            for (int i = 0; i < MaxMiniCardLogs; i++)
            {
                var slotObj = new GameObject($"CardSlot_{i}", typeof(RectTransform), typeof(Image), typeof(MiniCardLogSlotView));
                slotObj.layer = gameObject.layer;
                var slotRect = (RectTransform)slotObj.transform;
                slotRect.SetParent(miniRect, false);
                slotRect.anchorMin = Vector2.zero;
                slotRect.anchorMax = Vector2.zero;
                slotRect.pivot = new Vector2(0.5f, 0f);
                slotRect.anchoredPosition = GetSlotBasePosition(i);
                slotRect.sizeDelta = new Vector2(MiniCardWidth, MiniCardHeight);

                var borderImg = slotObj.GetComponent<Image>();
                borderImg.raycastTarget = true;

                var innerBgObj = new GameObject("InnerBg", typeof(RectTransform), typeof(Image));
                innerBgObj.layer = gameObject.layer;
                var innerBgRect = (RectTransform)innerBgObj.transform;
                innerBgRect.SetParent(slotRect, false);
                innerBgRect.anchorMin = Vector2.zero;
                innerBgRect.anchorMax = Vector2.one;
                innerBgRect.offsetMin = new Vector2(2f, 2f);
                innerBgRect.offsetMax = new Vector2(-2f, -2f);
                var innerBgImg = innerBgObj.GetComponent<Image>();
                innerBgImg.color = new Color(0.06f, 0.09f, 0.14f, 0.96f);
                innerBgImg.raycastTarget = false;

                var artObj = new GameObject("Artwork", typeof(RectTransform), typeof(Image));
                artObj.layer = gameObject.layer;
                var artRect = (RectTransform)artObj.transform;
                artRect.SetParent(slotRect, false);
                artRect.anchorMin = Vector2.zero;
                artRect.anchorMax = Vector2.one;
                artRect.offsetMin = new Vector2(3f, 3f);
                artRect.offsetMax = new Vector2(-3f, -3f);
                var artImg = artObj.GetComponent<Image>();
                artImg.preserveAspect = true;
                artImg.raycastTarget = false;

                var labelObj = new GameObject("FallbackLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObj.layer = gameObject.layer;
                var labelRect = (RectTransform)labelObj.transform;
                labelRect.SetParent(slotRect, false);
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(4f, 4f);
                labelRect.offsetMax = new Vector2(-4f, -4f);
                var fallbackTmp = labelObj.GetComponent<TextMeshProUGUI>();
                if (font != null) fallbackTmp.font = font;
                fallbackTmp.fontSize = 11f;
                fallbackTmp.color = new Color(0.92f, 0.95f, 1f);
                fallbackTmp.alignment = TextAlignmentOptions.Center;
                fallbackTmp.textWrappingMode = TextWrappingModes.Normal;
                fallbackTmp.overflowMode = TextOverflowModes.Ellipsis;
                fallbackTmp.raycastTarget = false;

                var latestObj = new GameObject("LatestLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                latestObj.layer = gameObject.layer;
                var latestRect = (RectTransform)latestObj.transform;
                latestRect.SetParent(slotRect, false);
                latestRect.anchorMin = latestRect.anchorMax = new Vector2(0.5f, 1f);
                latestRect.pivot = new Vector2(0.5f, 0f);
                latestRect.anchoredPosition = new Vector2(0f, 3f);
                latestRect.sizeDelta = new Vector2(MiniCardWidth, 20f);
                var latestTmp = latestObj.GetComponent<TextMeshProUGUI>();
                if (font != null) latestTmp.font = font;
                latestTmp.text = "최신";
                latestTmp.fontSize = 13f;
                latestTmp.fontStyle = FontStyles.Bold;
                latestTmp.color = new Color(1f, 0.83f, 0.35f);
                latestTmp.alignment = TextAlignmentOptions.Center;
                latestTmp.raycastTarget = false;

                var slotView = slotObj.GetComponent<MiniCardLogSlotView>();
                slotView.Initialize(this, i, slotRect, borderImg, artImg, fallbackTmp, latestTmp);
                slotObj.SetActive(false);
                _miniCardSlots.Add(slotView);
            }

            _miniCardLogRoot = miniObj;
            _miniCardLogRoot.SetActive(false);
        }

        private static Vector2 GetSlotBasePosition(int index) =>
            new(index * (MiniCardWidth + MiniCardSpacing) + MiniCardWidth * 0.5f, 0f);

        private void RefreshMiniCardSlots()
        {
            if (_miniCardLogRoot == null)
                return;

            bool hasAny = _miniCardLogs.Count > 0;
            _miniCardLogRoot.SetActive(hasAny);
            if (!hasAny)
            {
                HideMiniCardHoverAndDetail();
                return;
            }

            for (int i = 0; i < _miniCardSlots.Count; i++)
            {
                if (i < _miniCardLogs.Count)
                {
                    _miniCardSlots[i].Bind(_miniCardLogs[i].Card, i == _miniCardLogs.Count - 1, _miniCardLogs[i].IsConcealed);
                    if (i != _hoveredSlotIndex)
                        _miniCardSlots[i].ResetTransformImmediate(GetSlotBasePosition(i));
                }
                else
                {
                    _miniCardSlots[i].Bind(null);
                }
            }

            if (_hoveredSlotIndex >= 0 && _hoveredSlotIndex < _miniCardLogs.Count)
            {
                CardData hoveredCard = _miniCardLogs[_hoveredSlotIndex].Card;
                if (_detailOpenSlotIndex == _hoveredSlotIndex)
                    _onDetailRequested?.Invoke(hoveredCard, _miniCardLogs[_hoveredSlotIndex].UsageSummary);
                else
                    ShowHoverPreviewCard(_hoveredSlotIndex, hoveredCard);
            }
        }

        private void HandleSlotPointerEnter(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _miniCardLogs.Count)
                return;

            _hoveredSlotIndex = slotIndex;
            MiniCardLogSlotView slot = _miniCardSlots[slotIndex];
            slot.transform.SetAsLastSibling();
            slot.AnimateHover(GetSlotBasePosition(slotIndex) + Vector2.up * 8f, 1.1f);
            ShowHoverPreviewCard(slotIndex, _miniCardLogs[slotIndex].Card);
        }

        private void HandleSlotPointerExit(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < _miniCardSlots.Count)
                _miniCardSlots[slotIndex].AnimateHover(GetSlotBasePosition(slotIndex), 1f);

            if (_hoveredSlotIndex == slotIndex)
            {
                _hoveredSlotIndex = -1;
                HideHoverPreviewCard();
            }

            if (_detailOpenSlotIndex == slotIndex)
            {
                CardData card = slotIndex >= 0 && slotIndex < _miniCardLogs.Count
                    ? _miniCardLogs[slotIndex].Card
                    : null;
                _detailOpenSlotIndex = -1;
                _onDetailClosed?.Invoke(card);
            }
        }

        private void HandleSlotRightClick(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _miniCardLogs.Count)
                return;

            CardData card = _miniCardLogs[slotIndex].Card;
            if (_detailOpenSlotIndex == slotIndex)
            {
                _detailOpenSlotIndex = -1;
                _onDetailClosed?.Invoke(card);
                if (_hoveredSlotIndex == slotIndex)
                    ShowHoverPreviewCard(slotIndex, card);
                return;
            }

            _detailOpenSlotIndex = slotIndex;
            HideHoverPreviewCard();
            _onDetailRequested?.Invoke(card, _miniCardLogs[slotIndex].UsageSummary);
        }

        private void ShowHoverPreviewCard(int slotIndex, CardData card)
        {
            if (_cardViewPrefab == null || _miniCardLogRoot == null || card == null)
                return;

            if (_hoverPreviewCard == null)
            {
                _hoverPreviewCard = Instantiate(_cardViewPrefab, _miniCardLogRoot.transform);
                _hoverPreviewCard.name = "MiniCardHoverPreview";
                hoverParticipants.SetParent(_hoverPreviewCard.transform, false);
            }

            _hoverPreviewCard.Setup(new HandCard(0, card.namespaceId), card, null);
            MiniCardLogEntry entry = _miniCardLogs[slotIndex];
            hoverParticipants.gameObject.SetActive(entry.HasCaster);
            hoverParticipants.sizeDelta = new Vector2(entry.HasTarget ? 160f : 60f, 52f);
            hoverCasterImage.rectTransform.anchoredPosition = new Vector2(entry.HasTarget ? -48f : 0f, 0f);
            hoverTargetImage.gameObject.SetActive(entry.HasTarget);
            hoverTargetArrow.SetActive(entry.HasTarget);
            hoverCasterImage.sprite = entry.CasterSprite;
            hoverCasterImage.color = entry.CasterColor;
            hoverTargetImage.sprite = entry.TargetSprite;
            hoverTargetImage.color = entry.TargetColor;
            _hoverPreviewCard.SetFaceDown(entry.IsConcealed);
            _hoverPreviewCard.SetHoverAnimationEnabled(false);
            if (_hoverPreviewCard.TryGetComponent(out CanvasGroup cg))
            {
                cg.blocksRaycasts = false;
                cg.interactable = false;
                cg.alpha = 1f;
            }

            var previewRect = (RectTransform)_hoverPreviewCard.transform;
            previewRect.anchorMin = Vector2.zero;
            previewRect.anchorMax = Vector2.zero;
            previewRect.pivot = new Vector2(0.5f, 0f);
            previewRect.SetAsLastSibling();

            float halfWidth = Mathf.Max(95f, previewRect.rect.width * 0.5f);
            Vector2 slotBase = GetSlotBasePosition(slotIndex);
            float clampedX = Mathf.Max(halfWidth - 18f, slotBase.x);
            Vector2 startPos = new(clampedX, MiniCardHeight + 6f);
            Vector2 targetPos = new(clampedX, MiniCardHeight + 18f);

            _hoverPreviewPosMotion.TryCancel();
            _hoverPreviewScaleMotion.TryCancel();
            previewRect.anchoredPosition = startPos;
            previewRect.localScale = Vector3.one * 0.92f;
            _hoverPreviewCard.gameObject.SetActive(true);

            _hoverPreviewPosMotion = LMotion.Create(startPos, targetPos, 0.14f)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .WithEase(Ease.OutCubic)
                .BindToAnchoredPosition(previewRect)
                .AddTo(this);
            _hoverPreviewScaleMotion = LMotion.Create(Vector3.one * 0.92f, Vector3.one, 0.14f)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .WithEase(Ease.OutBack)
                .BindToLocalScale(previewRect)
                .AddTo(this);
        }

        private void HideHoverPreviewCard()
        {
            _hoverPreviewPosMotion.TryCancel();
            _hoverPreviewScaleMotion.TryCancel();
            if (_hoverPreviewCard != null)
                _hoverPreviewCard.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_detailOpenSlotIndex >= 0 && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                HandleSlotRightClick(_detailOpenSlotIndex);
        }

        private void OnDisable()
        {
            HideMiniCardHoverAndDetail();
        }

        private void HideMiniCardHoverAndDetail()
        {
            HideHoverPreviewCard();
            if (_detailOpenSlotIndex >= 0)
            {
                CardData card = _detailOpenSlotIndex < _miniCardLogs.Count
                    ? _miniCardLogs[_detailOpenSlotIndex].Card
                    : null;
                _detailOpenSlotIndex = -1;
                _onDetailClosed?.Invoke(card);
            }
            _hoveredSlotIndex = -1;
        }

        // 플레이어 이름이나 카드 문구가 TMP 서식으로 해석되지 않게 합니다.
        private static string EscapeMarkup(string text) => text.Replace("<", "<noparse><</noparse>");

        private void OnDestroy()
        {
            _openMotion.TryCancel();
            _hoverPreviewPosMotion.TryCancel();
            _hoverPreviewScaleMotion.TryCancel();
            openButton.onClick.RemoveListener(Open);
            closeButton.onClick.RemoveListener(Close);
            latestButton.onClick.RemoveListener(ScrollToLatest);
            scrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        }
    }
}
