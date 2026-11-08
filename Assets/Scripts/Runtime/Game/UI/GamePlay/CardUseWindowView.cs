using System;
using System.Collections.Generic;
using System.Text;
using LitMotion;
using LitMotion.Extensions;
using Potan.CoreUtils;
using R3;
using Runtime.Game.Board;
using Runtime.Game.Card;
using Runtime.Game.Card.ResponseCore;
using Runtime.Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class CardUseWindowView : MonoBehaviour
    {
        [SerializeField] private UICardView cardViewPrefab;
        [SerializeField] private UICardView tileAnnouncementView;
        [SerializeField] private RectTransform cardContainer;
        [SerializeField] private Button noResponseButton;
        [SerializeField] private TextMeshProUGUI noResponseButtonText;

        [Header("Counter Chain")]
        [SerializeField] private GameObject counterPanelRoot;
        [SerializeField] private TextMeshProUGUI counterChainText;
        [SerializeField] private TextMeshProUGUI counterResultText;
        [SerializeField, Min(0.1f)] private float counterResultDisplaySeconds = 4f;

        [Header("Presentation")]
        [SerializeField] private float enterDuration = 0.45f;
        [SerializeField] private float holdDuration = 2.0f;
        [SerializeField] private float exitDuration = 0.35f;
        [SerializeField] private float startScale = 0.35f;
        [SerializeField] private float centerScale = 1.35f;
        [SerializeField, Range(0f, 1f)] private float activeResponseAlpha = 0.9f;
        [SerializeField] private float stackScale = 1.15f;
        [SerializeField, Range(0f, 1f)] private float stackAlpha = 0.72f;
        [SerializeField] private float stackSpacing = 90f;

        private sealed class PresentedCard
        {
            public int EntryId;
            public int PlayerId;
            public CardData Card;
            public CardUseSelection Selection;
            public int ResponseTargetEntryId;
            public bool IsTrapTrigger;
            public bool IsCancelled;
            public bool IsTileAnnouncement;
            public bool IsFaceDown;
            public Transform ExitTarget;
            public GameObject PlacementVisual;
            public Renderer[] HiddenRenderers;
            public Image HiddenImage;
            public UICardView View;
            public CanvasGroup CanvasGroup;
            public MotionHandle Motion;
        }

        private int _shownCardPlayId;
        private int _summaryCardPlayId;
        private bool _hasCounterInSummary;
        private double _counterHideAt = double.PositiveInfinity;
        private bool _waitsForCounter;
        private bool _pendingStackExit;
        private PresentedCard _pendingSingleExitCard;
        private Vector2 _pendingSingleExitPosition;
        private readonly List<PresentedCard> _cards = new();
        private readonly List<UICardView> _pooledViews = new();
        private readonly Subject<Unit> _onPresentationCompleted = new();
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;

        public UICardView CardViewPrefab => cardViewPrefab;
        public Observable<Unit> OnNoResponseClicked => noResponseButton.onClick.AsObservable();
        public Observable<Unit> OnPresentationCompleted => _onPresentationCompleted.AsObservable();

        private void Awake()
        {
            noResponseButton.gameObject.SetActive(false);
            if (counterPanelRoot != null) counterPanelRoot.SetActive(false);
        }

        public void ShowTileAnnouncement(BoardSlotAnnouncement announcement, Transform tile, Color color)
        {
            ReleaseAllCards();
            _shownCardPlayId = 0;
            noResponseButton.gameObject.SetActive(false);
            UICardView view = tileAnnouncementView;
            BoardSlotDefinition slot = tile != null ? tile.GetComponent<TileObject>()?.Slot : null;
            string title = slot is DrawBoardSlotDefinition draw
                ? draw.IsWildDraw ? "와일드 카드" : "카드 획득"
                : slot is MoveBoardSlotDefinition ? "이동 효과" : "타일 효과";
            view.SetupTileAnnouncement(
                $"<size=65%><color=#ADB9CC>{announcement.TileIndex + 1}번 칸  ·  {announcement.PlayerLabel ?? $"P{announcement.PlayerId + 1}"} 도착</color></size>\n{title}",
                announcement.Description, color);
            var presented = new PresentedCard
            {
                IsTileAnnouncement = true,
                ExitTarget = tile,
                View = view,
                CanvasGroup = view.GetComponent<CanvasGroup>(),
            };
            _cards.Add(presented);
            PlaySingleCardPresentation(presented, tile, false, tile);
        }

        public void Show(
            int cardPlayId,
            int entryId,
            int playerId,
            CardData card,
            bool faceDown,
            CardUseSelection selection,
            bool waitsForCounter,
            bool canRespond,
            bool isTrapTrigger,
            Transform sourceTransform,
            bool startsFromHand,
            Transform exitTarget,
            Transform entranceWaypoint)
        {
            if (_shownCardPlayId != cardPlayId)
            {
                ReleaseAllCards();
                _shownCardPlayId = cardPlayId;
                _summaryCardPlayId = cardPlayId;
                _hasCounterInSummary = false;
                _counterHideAt = double.PositiveInfinity;
                if (counterPanelRoot != null) counterPanelRoot.SetActive(false);
                SetChainText(counterChainText, "");
                SetChainText(counterResultText, "");
            }
            _waitsForCounter = waitsForCounter;

            UICardView cardView = TakeCardView();
            cardView.Setup(new HandCard(0, card.namespaceId), card, null);
            cardView.SetFaceDown(faceDown);
            cardView.SetHoverAnimationEnabled(false);
            cardView.SetDetailCallbacks(_onDetailRequested, _onDetailClosed);

            var presentedCard = new PresentedCard
            {
                EntryId = entryId,
                PlayerId = playerId,
                Card = card,
                Selection = selection,
                ResponseTargetEntryId = _cards.Count == 0
                    ? -1
                    : card.responseTarget == CardResponseTarget.RootCard
                        ? _cards[0].EntryId
                        : _cards[^1].EntryId,
                IsTrapTrigger = isTrapTrigger,
                IsFaceDown = faceDown,
                ExitTarget = exitTarget,
                View = cardView,
                CanvasGroup = cardView.GetComponent<CanvasGroup>(),
            };
            // 서버 배치가 먼저 도착해도 이동 중인 카드와 겹쳐 보이지 않게 합니다.
            if (exitTarget != null)
            {
                presentedCard.HiddenRenderers = exitTarget.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer renderer in presentedCard.HiddenRenderers)
                    renderer.forceRenderingOff = true;
                presentedCard.HiddenImage = exitTarget.GetComponent<Image>();
                if (presentedCard.HiddenImage != null)
                    presentedCard.HiddenImage.enabled = false;
            }
            _cards.Add(presentedCard);

            ShiftStackLeft();
            if (waitsForCounter)
            {
                PlayEntrance(presentedCard, sourceTransform, startsFromHand, entranceWaypoint);
            }
            else
            {
                PlaySingleCardPresentation(
                    presentedCard,
                    sourceTransform,
                    startsFromHand,
                    exitTarget);
            }
            RefreshActiveCards();

            noResponseButton.gameObject.SetActive(canRespond);
            noResponseButton.interactable = canRespond;

            DevLog.Log(isTrapTrigger
                ? $"[Trap] Player {playerId} triggered {card.cardName}."
                : $"[CardUse] Player {playerId} used {card.cardName}.");
        }

        public void Hide(int cardPlayId)
        {
            if (cardPlayId != _shownCardPlayId)
                return;

            noResponseButton.gameObject.SetActive(false);
            if (!_waitsForCounter)
                return;

            if (AnyCardDetailOpen())
            {
                _pendingStackExit = true;
                return;
            }

            PlayStackExit();
        }

        public void UpdateNoResponseButtonText(int remainingSeconds)
        {
            noResponseButtonText.SetText("대응하지 않기 ({0}초)", remainingSeconds);
        }

        public void ShowServerResult(int cardPlayId, string result)
        {
            // 퇴장 후 도착한 확정 결과도 유지하되 다음 공방의 화면을 덮어쓰지 않습니다.
            if (cardPlayId != _summaryCardPlayId || !_hasCounterInSummary)
                return;
            if (counterPanelRoot != null) counterPanelRoot.SetActive(true);
            SetChainText(counterResultText, $"최종 결과: {result}");
            // 결과를 읽을 시간은 게임 배속의 영향을 받지 않습니다.
            _counterHideAt = Time.unscaledTimeAsDouble + Mathf.Max(0.1f, counterResultDisplaySeconds);
        }

        private void Update()
        {
            if (_pendingSingleExitCard != null && !AnyCardDetailOpen())
            {
                PresentedCard card = _pendingSingleExitCard;
                Vector2 exitPos = _pendingSingleExitPosition;
                _pendingSingleExitCard = null;
                card.Motion.TryCancel();
                card.Motion = CreateExitMotion(card, Vector2.zero, Vector3.one * centerScale,
                    exitPos, CompletePresentation).AddTo(this);
            }
            else if (_pendingStackExit && !AnyCardDetailOpen())
            {
                _pendingStackExit = false;
                PlayStackExit();
            }

            if (Time.unscaledTimeAsDouble < _counterHideAt) return;
            if (counterPanelRoot != null) counterPanelRoot.SetActive(false);
            _counterHideAt = double.PositiveInfinity;
        }

        private static void SetChainText(TextMeshProUGUI label, string text)
        {
            if (label == null) return;
            label.richText = false;
            label.SetText(text);
        }

        public void MarkNoResponse()
        {
            noResponseButton.interactable = false;
            noResponseButton.gameObject.SetActive(false);
        }

        public void SetDetailCallbacks(
            Action<CardData> onDetailRequested,
            Action<CardData> onDetailClosed)
        {
            _onDetailRequested = onDetailRequested;
            _onDetailClosed = onDetailClosed;
            for (int i = 0; i < _cards.Count; i++)
                _cards[i].View.SetDetailCallbacks(onDetailRequested, onDetailClosed);
        }

        private UICardView TakeCardView()
        {
            if (_pooledViews.Count == 0)
                return Instantiate(cardViewPrefab, cardContainer);

            int last = _pooledViews.Count - 1;
            UICardView cardView = _pooledViews[last];
            _pooledViews.RemoveAt(last);
            return cardView;
        }

        private void ShiftStackLeft()
        {
            for (int i = 0; i < _cards.Count - 1; i++)
            {
                PresentedCard card = _cards[i];
                RectTransform cardTransform = (RectTransform)card.View.transform;
                Vector2 targetPosition = Vector2.left * stackSpacing * (_cards.Count - 1 - i);
                card.Motion.TryCancel();
                card.Motion = LSequence.Create()
                    .Append(LMotion.Create(
                            cardTransform.anchoredPosition,
                            targetPosition,
                            enterDuration)
                        .WithEase(Ease.OutCubic)
                        .BindToAnchoredPosition(cardTransform))
                    .Join(LMotion.Create(
                            cardTransform.localScale,
                            Vector3.one * stackScale,
                            enterDuration)
                        .WithEase(Ease.OutCubic)
                        .BindToLocalScale(cardTransform))
                    .Join(LMotion.Create(
                            card.CanvasGroup.alpha,
                            stackAlpha,
                            enterDuration)
                        .BindToAlpha(card.CanvasGroup))
                    .Run()
                    .AddTo(this);
            }
        }

        private void PlayEntrance(
            PresentedCard card,
            Transform sourceTransform,
            bool startsFromHand,
            Transform entranceWaypoint)
        {
            var cardTransform = (RectTransform)card.View.transform;
            Vector2 startPosition = sourceTransform != null
                ? GetLocalPosition(sourceTransform)
                : Vector2.zero;
            float presentationStartScale = startsFromHand && sourceTransform != null
                ? sourceTransform.localScale.x
                : startScale;

            cardTransform.anchoredPosition = startPosition;
            cardTransform.localScale = Vector3.one * presentationStartScale;
            cardTransform.SetAsLastSibling();

            MotionSequenceBuilder positionSequence = LSequence.Create();
            if (entranceWaypoint != null)
            {
                Vector2 waypointPosition = GetLocalPosition(entranceWaypoint);
                positionSequence = positionSequence
                    .Append(LMotion.Create(startPosition, waypointPosition, enterDuration * 0.45f)
                        .WithEase(Ease.OutCubic)
                        .BindToAnchoredPosition(cardTransform))
                    .Append(LMotion.Create(waypointPosition, Vector2.zero, enterDuration * 0.55f)
                        .WithEase(Ease.InOutCubic)
                        .BindToAnchoredPosition(cardTransform));
            }
            else
            {
                positionSequence = positionSequence.Append(
                    LMotion.Create(startPosition, Vector2.zero, enterDuration)
                        .WithEase(Ease.OutCubic)
                        .BindToAnchoredPosition(cardTransform));
            }

            card.Motion = positionSequence
                .Join(LMotion.Create(
                        Vector3.one * presentationStartScale,
                        Vector3.one * centerScale,
                        enterDuration)
                    .WithEase(Ease.OutBack)
                    .BindToLocalScale(cardTransform))
                .Join(LMotion.Create(
                        card.CanvasGroup.alpha,
                        activeResponseAlpha,
                        enterDuration)
                    .BindToAlpha(card.CanvasGroup))
                .Run()
                .AddTo(this);
        }

        private void PlaySingleCardPresentation(
            PresentedCard card,
            Transform sourceTransform,
            bool startsFromHand,
            Transform exitTarget)
        {
            RectTransform cardTransform = (RectTransform)card.View.transform;
            Vector2 startPosition = sourceTransform != null
                ? GetLocalPosition(sourceTransform)
                : Vector2.zero;
            float presentationStartScale = startsFromHand && sourceTransform != null
                ? sourceTransform.localScale.x
                : startScale;
            Vector2 exitPosition = exitTarget != null
                ? GetLocalPosition(exitTarget)
                : GetRightExitPosition(cardTransform);

            cardTransform.anchoredPosition = startPosition;
            cardTransform.localScale = Vector3.one * presentationStartScale;
            cardTransform.SetAsLastSibling();

            MotionSequenceBuilder sequence = LSequence.Create()
                .Append(LMotion.Create(startPosition, Vector2.zero, enterDuration)
                    .WithEase(Ease.OutCubic)
                    .BindToAnchoredPosition(cardTransform))
                .Join(LMotion.Create(
                        Vector3.one * presentationStartScale,
                        Vector3.one * centerScale,
                        enterDuration)
                    .WithEase(Ease.OutBack)
                    .BindToLocalScale(cardTransform))
                .Append(LMotion.Create(0f, 1f, holdDuration)
                    .WithOnComplete(() => BeginSingleCardExitWhenReady(card, exitPosition))
                    .Bind(_ => { }));

            card.Motion.TryCancel();
            card.Motion = sequence
                .Run()
                .AddTo(this);
        }

        private void PlayStackExit()
        {
            if (_cards.Count == 0)
            {
                CompletePresentation();
                return;
            }

            int remainingCards = _cards.Count;
            for (int i = 0; i < _cards.Count; i++)
            {
                PresentedCard card = _cards[i];
                RectTransform cardTransform = (RectTransform)card.View.transform;
                bool exitsToPlacement = !card.IsCancelled && card.ExitTarget != null;
                Vector2 exitPosition = exitsToPlacement
                    ? GetLocalPosition(card.ExitTarget)
                    : GetRightExitPosition(cardTransform) + Vector2.right * i * 20f;
                card.Motion.TryCancel();
                card.Motion = CreateExitMotion(card, cardTransform.anchoredPosition,
                    cardTransform.localScale, exitPosition, () =>
                {
                    remainingCards--;
                    if (remainingCards == 0)
                        CompletePresentation();
                }).AddTo(this);
            }
        }

        private MotionHandle CreateExitMotion(PresentedCard card, Vector2 startPosition,
            Vector3 initialScale, Vector2 exitPosition, Action onComplete)
        {
            var rect = (RectTransform)card.View.transform;
            bool placement = !card.IsCancelled && card.ExitTarget != null;
            Camera worldCamera = Camera.main;
            bool worldPlacement = placement && card.ExitTarget is not RectTransform && worldCamera != null;
            Vector3 worldStart = default;
            Vector3 worldScale = default;
            Quaternion worldRotation = default;

            return LMotion.Create(0f, 1f, exitDuration)
                .WithOnComplete(onComplete)
                .Bind(progress =>
                {
                    float move = Mathf.SmoothStep(0f, 1f, progress);
                    if (card.IsTileAnnouncement)
                    {
                        // 타일 자체를 복제하거나 숨기지 않고 안내 카드만 원점으로 축소합니다.
                        rect.anchoredPosition = Vector2.Lerp(startPosition,
                            card.ExitTarget != null ? GetLocalPosition(card.ExitTarget) : exitPosition, move);
                        rect.localScale = Vector3.Lerp(initialScale, Vector3.zero, move);
                        card.CanvasGroup.alpha = 1f - move;
                        return;
                    }
                    if (!placement)
                    {
                        rect.localScale = Vector3.Lerp(initialScale, initialScale * 1.2f, move);
                        card.CanvasGroup.alpha = 1f - move;
                        return;
                    }

                    card.CanvasGroup.alpha = 1f;
                    card.CanvasGroup.blocksRaycasts = false;
                    if (!worldPlacement && card.ExitTarget is RectTransform targetRect)
                    {
                        Vector3 targetScale = new Vector3(
                            targetRect.rect.width * targetRect.lossyScale.x / (rect.rect.width * cardContainer.lossyScale.x),
                            targetRect.rect.height * targetRect.lossyScale.y / (rect.rect.height * cardContainer.lossyScale.y), 1f);
                        rect.localScale = Vector3.Lerp(initialScale, targetScale, move);
                    }
                    if (progress < 0.5f)
                    {
                        rect.anchoredPosition = Vector2.Lerp(startPosition, GetLocalPosition(card.ExitTarget), move);
                        rect.localRotation = Quaternion.Euler(0f, progress * 180f, 0f);
                        return;
                    }

                    float settle = Mathf.SmoothStep(0f, 1f, (progress - 0.5f) * 2f);
                    if (worldPlacement)
                    {
                        if (card.PlacementVisual == null)
                        {
                            // 옆면을 보이는 순간 같은 화면 위치의 3D 카드로 넘깁니다.
                            Vector2 screen = RectTransformUtility.WorldToScreenPoint(GetCanvasCamera(), rect.position);
                            float depth = Mathf.Max(worldCamera.nearClipPlane + 0.1f,
                                worldCamera.WorldToScreenPoint(card.ExitTarget.position).z);
                            worldStart = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
                            worldRotation = worldCamera.transform.rotation * Quaternion.Euler(0f, 90f, 0f);
                            var corners = new Vector3[4];
                            rect.GetWorldCorners(corners);
                            float screenHeight = Vector2.Distance(
                                RectTransformUtility.WorldToScreenPoint(GetCanvasCamera(), corners[0]),
                                RectTransformUtility.WorldToScreenPoint(GetCanvasCamera(), corners[1]));
                            float height = Vector3.Distance(worldStart, worldCamera.ScreenToWorldPoint(
                                new Vector3(screen.x, screen.y + screenHeight, depth)));
                            SpriteRenderer sprite = card.ExitTarget.GetComponent<SpriteRenderer>();
                            float spriteHeight = sprite != null && sprite.sprite != null ? sprite.sprite.bounds.size.y : 1f;
                            Vector3 targetScale = card.ExitTarget.lossyScale;
                            worldScale = targetScale * (height / Mathf.Max(0.001f, spriteHeight * targetScale.y));
                            worldScale.z = targetScale.z;
                            card.PlacementVisual = Instantiate(card.ExitTarget.gameObject);
                            foreach (Renderer renderer in card.PlacementVisual.GetComponentsInChildren<Renderer>(true))
                                renderer.forceRenderingOff = false;
                            foreach (Collider collider in card.PlacementVisual.GetComponentsInChildren<Collider>(true))
                                collider.enabled = false;
                            card.PlacementVisual.SetActive(true);
                            card.View.gameObject.SetActive(false);
                        }
                        Transform visual = card.PlacementVisual.transform;
                        visual.position = Vector3.Lerp(worldStart, card.ExitTarget.position, settle);
                        visual.rotation = Quaternion.Slerp(worldRotation, card.ExitTarget.rotation, settle);
                        visual.localScale = Vector3.Lerp(worldScale, card.ExitTarget.lossyScale, settle);
                    }
                    else
                    {
                        card.View.SetPlacementBack(card.HiddenImage);
                        rect.anchoredPosition = Vector2.Lerp(startPosition, GetLocalPosition(card.ExitTarget), move);
                        rect.localRotation = Quaternion.Euler(0f, -90f * (1f - settle), 0f);
                    }
                });
        }

        private Camera GetCanvasCamera()
        {
            Canvas canvas = cardContainer.GetComponentInParent<Canvas>();
            return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        }

        private void RefreshActiveCards()
        {
            PresentedCard root = _cards[0];
            CardResponseResolution resolution = CardResponseStackResolver.Resolve(
                _cards,
                new CardResponseResolution(),
                card => card.EntryId,
                card => card.Selection,
                (card, currentResolution) =>
                {
                    var context = new CardResponseContext(
                        card.PlayerId,
                        card.EntryId,
                        card.PlayerId,
                        card.Card,
                        currentResolution.GetSelection(card.EntryId),
                        root.EntryId,
                        root.PlayerId,
                        root.Card,
                        currentResolution.GetSelection(root.EntryId),
                        card.ResponseTargetEntryId,
                        card.Selection,
                        root.IsTrapTrigger);
                    CardResponseRules.Apply(card.Card, context, currentResolution);
                });

            for (int i = 0; i < _cards.Count; i++)
            {
                PresentedCard card = _cards[i];
                card.IsCancelled = resolution.IsCancelled(card.EntryId);
                card.View.SetUsable(!card.IsCancelled);
            }

            RefreshCounterSummary();
        }

        private void RefreshCounterSummary()
        {
            _counterHideAt = double.PositiveInfinity;
            _hasCounterInSummary = _cards.Count > 1;
            if (counterPanelRoot != null) counterPanelRoot.SetActive(_hasCounterInSummary);
            if (!_hasCounterInSummary) return;

            var text = new StringBuilder();
            for (int i = 0; i < _cards.Count; i++)
            {
                PresentedCard card = _cards[i];
                if (i > 0) text.Append(" → ");
                text.Append(card.IsFaceDown ? "비공개 카드" : card.Card.cardName);
            }
            SetChainText(counterChainText, text.ToString());
            SetChainText(counterResultText, "");
        }

        private Vector2 GetRightExitPosition(RectTransform cardTransform)
        {
            return new Vector2(
                cardContainer.rect.xMax + cardTransform.rect.width * centerScale,
                cardTransform.anchoredPosition.y);
        }

        private Vector2 GetLocalPosition(Transform target)
        {
            if (target is RectTransform)
                return (Vector2)cardContainer.InverseTransformPoint(target.position);

            Camera worldCamera = Camera.main;
            if (worldCamera == null)
                return Vector2.zero;

            Vector2 screenPosition = worldCamera.WorldToScreenPoint(target.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                cardContainer,
                screenPosition,
                GetCanvasCamera(),
                out Vector2 localPosition);
            return localPosition;
        }

        private void CompletePresentation()
        {
            ReleaseAllCards();
            _shownCardPlayId = 0;
            _onPresentationCompleted.OnNext(Unit.Default);
        }

        private void ReleaseAllCards()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                PresentedCard card = _cards[i];
                card.Motion.TryCancel();
                if (card.PlacementVisual != null)
                {
                    card.PlacementVisual.SetActive(false);
                    Destroy(card.PlacementVisual);
                }
                if (card.HiddenRenderers != null)
                    foreach (Renderer renderer in card.HiddenRenderers)
                        if (renderer != null)
                            renderer.forceRenderingOff = false;
                if (card.HiddenImage != null)
                    card.HiddenImage.enabled = true;
                card.View.transform.localRotation = Quaternion.identity;
                card.View.Release();
                // 타일 안내는 전용 뷰로 재사용해 일반 카드 풀에 외형이 섞이지 않게 합니다.
                if (!card.IsTileAnnouncement)
                    _pooledViews.Add(card.View);
            }

            _cards.Clear();
            _waitsForCounter = false;
            _pendingStackExit = false;
            _pendingSingleExitCard = null;
        }

        private bool AnyCardDetailOpen()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i].View != null && _cards[i].View.IsDetailOpen)
                    return true;
            }
            return false;
        }

        private void BeginSingleCardExitWhenReady(PresentedCard card, Vector2 exitPosition)
        {
            if (AnyCardDetailOpen())
            {
                _pendingSingleExitCard = card;
                _pendingSingleExitPosition = exitPosition;
                return;
            }

            card.Motion.TryCancel();
            card.Motion = CreateExitMotion(card, Vector2.zero, Vector3.one * centerScale,
                exitPosition, CompletePresentation).AddTo(this);
        }

        private void OnDestroy()
        {
            ReleaseAllCards();
            _onPresentationCompleted.Dispose();
        }
    }
}
