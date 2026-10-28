using System;
using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.Board;
using Runtime.Game.Presentation.PlayerPiece;
using Runtime.Game.UI.Common;
using Runtime.Game.UI.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Runtime.Game.UI.GamePlay
{
    public readonly struct CardDragUseRequest
    {
        public readonly int CardInstanceId;
        public readonly CardUseSelection Selection;
        public readonly bool HasDirectSelection;

        public CardDragUseRequest(int cardInstanceId, CardUseSelection selection, bool hasDirectSelection)
        {
            CardInstanceId = cardInstanceId;
            Selection = selection;
            HasDirectSelection = hasDirectSelection;
        }
    }

    // 손패의 생성, 재사용, 필터링과 화면 배치를 한 곳에서 관리합니다.
    public class HandCardContainerView : MonoBehaviour
    {
        [SerializeField] private UICardView cardViewPrefab;
        [SerializeField] private RectTransform container;

        [Header("Layout")]
        [SerializeField] private float cardSpacing = 130f;
        [SerializeField] private float curveHeight = 25f;
        [SerializeField] private float maxFanAngle = 8f;
        [SerializeField] private bool animateLayout = true;
        [SerializeField, Min(0.01f)] private float drawDuration = 0.65f;
        [SerializeField, Min(0f)] private float drawStagger = 0.08f;
        [SerializeField, Min(0.01f)] private float discardDuration = 0.55f;
        [SerializeField, Min(0f)] private float discardLift = 180f;

        [Header("Drag")]
        [SerializeField, Min(0f)] private float targetDetectionRadius = 110f;

        private readonly List<UICardView> _cardViews = new();
        private readonly List<UICardView> _pooledCardViews = new();
        private readonly List<UICardView> _fadingCardViews = new();
        private Predicate<int> _usabilityFilter;
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;
        private Action<CardDragUseRequest> _onDragUseRequested;
        private UICardView _draggedCard;
        private float _nextDrawTime;
        private PlayerProfileView[] _profiles = Array.Empty<PlayerProfileView>();
        private PlayerPieceView[] _pieces = Array.Empty<PlayerPieceView>();
        private TileObject[] _tiles = Array.Empty<TileObject>();

        public void Add(HandCard handCard, CardData card, Action<int> onClicked,
            UICardView.DrawOrigin? drawOrigin = null, RectTransform sourceProfile = null)
        {
            bool fromDeck = !drawOrigin.HasValue && sourceProfile == null;
            UICardView cardView = TakeCardView();
            cardView.Setup(handCard, card, onClicked);
            cardView.SetDragCallbacks(OnBeginCardDrag, OnCardDrag, OnEndCardDrag);
            cardView.SetDetailCallbacks(_onDetailRequested, _onDetailClosed);
            cardView.SetUsable(IsCardUsable(cardView));
            _cardViews.Add(cardView);
            RefreshLayout();
            if (sourceProfile != null)
            {
                drawOrigin = new UICardView.DrawOrigin
                {
                    Position = GetProfilePosition(sourceProfile),
                    Rotation = container.rotation,
                    Scale = container.lossyScale * 0.45f
                };
            }
            if (!drawOrigin.HasValue)
            {
                Canvas canvas = container.GetComponentInParent<Canvas>().rootCanvas;
                RectTransform canvasRect = (RectTransform)canvas.transform;
                Vector3 position = canvasRect.TransformPoint(new Vector3(
                    canvasRect.rect.xMin - ((RectTransform)cardView.transform).rect.width,
                    canvasRect.rect.center.y, 0f));
                drawOrigin = new UICardView.DrawOrigin
                {
                    Position = position,
                    Rotation = canvasRect.rotation * Quaternion.Euler(0f, -28f, -16f),
                    Scale = container.lossyScale * 0.72f
                };
            }
            // 묶음 드로우를 짧게 엇갈리게 하되 대량 지급으로 대기 시간이 길어지지 않게 합니다.
            float delay = fromDeck ? Mathf.Clamp(_nextDrawTime - Time.unscaledTime, 0f, 0.32f) : 0f;
            if (fromDeck) _nextDrawTime = Time.unscaledTime + delay + drawStagger;
            cardView.AnimateDraw(drawOrigin.Value, drawDuration, delay);
        }

        public void Remove(int instanceId, RectTransform destinationProfile = null)
        {
            for (int i = 0; i < _cardViews.Count; i++)
            {
                UICardView cardView = _cardViews[i];
                if (cardView.InstanceId != instanceId)
                    continue;

                _cardViews.RemoveAt(i);
                if (_draggedCard == cardView)
                {
                    _draggedCard = null;
                    SetHandHoverEnabled(true);
                }
                RefreshLayout();

                if (!cardView.gameObject.activeSelf)
                {
                    ReturnToPool(cardView);
                    return;
                }

                _fadingCardViews.Add(cardView);
                Vector3 destination = destinationProfile != null
                    ? GetProfilePosition(destinationProfile)
                    : cardView.transform.position + container.TransformVector(Vector3.up * discardLift);
                cardView.AnimateRemoval(destination, discardDuration, destinationProfile != null, () =>
                {
                    _fadingCardViews.Remove(cardView);
                    ReturnToPool(cardView);
                });
                return;
            }
        }

        public void ClearImmediate()
        {
            _nextDrawTime = 0f;
            for (int i = 0; i < _cardViews.Count; i++)
                ReturnToPool(_cardViews[i]);

            for (int i = 0; i < _fadingCardViews.Count; i++)
                ReturnToPool(_fadingCardViews[i]);

            _cardViews.Clear();
            _fadingCardViews.Clear();
            _usabilityFilter = null;
            _draggedCard = null;
        }

        private Vector3 GetProfilePosition(RectTransform profile)
        {
            Canvas sourceCanvas = profile.GetComponentInParent<Canvas>().rootCanvas;
            Canvas handCanvas = container.GetComponentInParent<Canvas>().rootCanvas;
            Camera sourceCamera = sourceCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : sourceCanvas.worldCamera;
            Camera handCamera = handCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : handCanvas.worldCamera;
            Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                sourceCamera, profile.TransformPoint(profile.rect.center));
            RectTransformUtility.ScreenPointToWorldPointInRectangle(
                container, screenPosition, handCamera, out Vector3 position);
            return position;
        }

        public void SetUsabilityFilter(Predicate<int> usabilityFilter)
        {
            _usabilityFilter = usabilityFilter;
            for (int i = 0; i < _cardViews.Count; i++)
            {
                UICardView cardView = _cardViews[i];
                cardView.SetUsable(IsCardUsable(cardView));
            }
        }

        public void ShowAll()
        {
            SetUsabilityFilter(null);
        }

        public bool TryTakeCardTransform(int instanceId, out RectTransform cardTransform)
        {
            for (int i = 0; i < _cardViews.Count; i++)
            {
                UICardView cardView = _cardViews[i];
                if (cardView.gameObject.activeSelf && cardView.InstanceId == instanceId)
                {
                    cardTransform = (RectTransform)cardView.transform;
                    cardView.SetVisible(false);
                    RefreshLayout();
                    return true;
                }
            }

            cardTransform = null;
            return false;
        }

        public void SetDetailCallbacks(
            Action<CardData> onDetailRequested,
            Action<CardData> onDetailClosed)
        {
            _onDetailRequested = onDetailRequested;
            _onDetailClosed = onDetailClosed;
            for (int i = 0; i < _cardViews.Count; i++)
                _cardViews[i].SetDetailCallbacks(onDetailRequested, onDetailClosed);
        }

        public void SetDragUseCallback(Action<CardDragUseRequest> onDragUseRequested)
        {
            _onDragUseRequested = onDragUseRequested;
        }

        private void OnBeginCardDrag(UICardView cardView, PointerEventData eventData)
        {
            _draggedCard = cardView;
            SetHandHoverEnabled(false);
            if (_profiles == null || _profiles.Length == 0)
                _profiles = FindObjectsByType<PlayerProfileView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (_pieces == null || _pieces.Length == 0)
                _pieces = FindObjectsByType<PlayerPieceView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (_tiles == null || _tiles.Length == 0)
                _tiles = FindObjectsByType<TileObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        }

        private void OnCardDrag(UICardView cardView, PointerEventData eventData)
        {
            if (cardView != _draggedCard)
                return;

            cardView.SetDragPosition(eventData.position, eventData.pressEventCamera);
            ReorderDraggedCard(eventData);

            if (IsPointerInHand(eventData))
            {
                cardView.SetDragFeedback(false, default, 0f);
                return;
            }

            if (!TryGetUseRequest(cardView, eventData, out CardDragUseRequest request,
                    out _, out Vector2 targetPosition))
            {
                cardView.SetDragFeedback(false, default, 0f);
                return;
            }

            bool showArrow =
                request.HasDirectSelection &&
                (cardView.cardData.targetSelector?.SelectionMode ??
                 CardTargetSelector.CardTargetSelectionMode.Self) !=
                CardTargetSelector.CardTargetSelectionMode.Self;
            cardView.SetDragFeedback(showArrow, targetPosition, 1f);
        }

        private void OnEndCardDrag(UICardView cardView, PointerEventData eventData)
        {
            CardDragUseRequest request = default;
            bool shouldUse =
                !IsPointerInHand(eventData) &&
                TryGetUseRequest(
                    cardView,
                    eventData,
                    out request,
                    out _,
                    out _);

            _draggedCard = null;
            SetHandHoverEnabled(true);
            RefreshLayout();

            // 포인터 입력이 완전히 끝난 뒤 요청해야 대상 선택기가 정상 입력 상태로 열립니다.
            if (shouldUse)
                _onDragUseRequested?.Invoke(request);
        }

        private void SetHandHoverEnabled(bool enabled)
        {
            for (int i = 0; i < _cardViews.Count; i++)
                _cardViews[i].SetHoverAnimationEnabled(enabled);
        }

        private void ReorderDraggedCard(PointerEventData eventData)
        {
            if (!IsPointerInHand(eventData))
                return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                container, eventData.position, eventData.pressEventCamera, out Vector2 local);
            int oldIndex = _cardViews.IndexOf(_draggedCard);
            int newIndex = Mathf.Clamp(
                Mathf.RoundToInt(local.x / cardSpacing + (_cardViews.Count - 1) * 0.5f),
                0,
                _cardViews.Count - 1);
            if (oldIndex == newIndex)
                return;

            _cardViews.RemoveAt(oldIndex);
            _cardViews.Insert(newIndex, _draggedCard);
            RefreshLayout();
        }

        private bool IsPointerInHand(PointerEventData eventData)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(
                container,
                eventData.position,
                eventData.pressEventCamera);
        }

        private bool TryGetUseRequest(
            UICardView cardView,
            PointerEventData eventData,
            out CardDragUseRequest request,
            out UnityEngine.Object target,
            out Vector2 targetPosition)
        {
            request = default;
            target = null;
            targetPosition = eventData.position;
            if (!IsCardUsable(cardView))
                return false;

            CardTargetSelector.CardTargetSelectionMode mode =
                cardView.cardData.targetSelector?.SelectionMode ??
                CardTargetSelector.CardTargetSelectionMode.Self;
            GameObject hit = eventData.pointerCurrentRaycast.gameObject;

            if (mode == CardTargetSelector.CardTargetSelectionMode.SelectPlayer)
            {
                PlayerProfileView profile = hit != null ? hit.GetComponentInParent<PlayerProfileView>() : null;
                PlayerPieceView piece = hit != null ? hit.GetComponentInParent<PlayerPieceView>() : null;
                FindNearestPlayerTarget(eventData.position, eventData.pressEventCamera, ref profile, ref piece);
                int playerId = profile != null ? profile.PlayerId : piece != null ? piece.PlayerId : -1;
                Component component = profile != null ? profile : piece;
                if (playerId >= 0)
                {
                    target = component;
                    Camera camera = component.transform is RectTransform
                        ? eventData.pressEventCamera
                        : Camera.main;
                    targetPosition = RectTransformUtility.WorldToScreenPoint(
                        camera, component.transform.position);
                    request = new CardDragUseRequest(
                        cardView.InstanceId, new CardUseSelection(playerId), true);
                    return true;
                }
            }
            else if (mode == CardTargetSelector.CardTargetSelectionMode.SelectBoardTile)
            {
                TileObject tile = hit != null ? hit.GetComponentInParent<TileObject>() : null;
                PlayerPieceView piece = hit != null ? hit.GetComponentInParent<PlayerPieceView>() : null;
                FindNearestTileTarget(eventData.position, ref tile, ref piece);
                int playerId = tile != null ? tile.PlayerId : piece != null ? piece.PlayerId : -1;
                int tileIndex = tile != null ? tile.TileIndex : piece != null ? piece.CurrentTileIndex : -1;
                Component component = tile != null ? tile : piece;
                if (playerId >= 0 && tileIndex >= 0)
                {
                    target = component;
                    targetPosition = RectTransformUtility.WorldToScreenPoint(
                        Camera.main, component.transform.position);
                    request = new CardDragUseRequest(
                        cardView.InstanceId, new CardUseSelection(playerId, tileIndex), true);
                    return true;
                }
            }

            // 직접 대상을 가리키지 않으면 기존 대상 선택 UI를 사용합니다.
            target = this;
            bool direct = mode == CardTargetSelector.CardTargetSelectionMode.Self;
            request = new CardDragUseRequest(
                cardView.InstanceId,
                CardUseSelection.Invalid,
                direct);
            return true;
        }

        private bool IsCardUsable(UICardView cardView)
        {
            return _usabilityFilter != null
                ? _usabilityFilter(cardView.InstanceId)
                : cardView.cardData.cardType != CardType.Counter;
        }

        private void FindNearestPlayerTarget(
            Vector2 pointerPosition,
            Camera eventCamera,
            ref PlayerProfileView profile,
            ref PlayerPieceView piece)
        {
            if (profile != null || piece != null)
                return;

            float bestDistance = targetDetectionRadius * targetDetectionRadius;
            for (int i = 0; i < _profiles.Length; i++)
            {
                Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                    eventCamera, _profiles[i].transform.position);
                float distance = (screenPosition - pointerPosition).sqrMagnitude;
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    profile = _profiles[i];
                }
            }

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                for (int i = 0; i < _pieces.Length; i++)
                {
                    if (_pieces[i] == null) continue;
                    Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                        mainCamera, _pieces[i].transform.position);
                    float distance = (screenPosition - pointerPosition).sqrMagnitude;
                    if (distance <= bestDistance)
                    {
                        bestDistance = distance;
                        profile = null;
                        piece = _pieces[i];
                    }
                }
            }
        }

        private void FindNearestTileTarget(
            Vector2 pointerPosition,
            ref TileObject tile,
            ref PlayerPieceView piece)
        {
            if (tile != null || piece != null)
                return;

            Camera mainCamera = Camera.main;
            if (mainCamera == null)
                return;

            float bestDistance = targetDetectionRadius * targetDetectionRadius;
            for (int i = 0; i < _tiles.Length; i++)
            {
                if (_tiles[i] == null) continue;
                Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                    mainCamera, _tiles[i].transform.position);
                float distance = (screenPosition - pointerPosition).sqrMagnitude;
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    tile = _tiles[i];
                }
            }

            for (int i = 0; i < _pieces.Length; i++)
            {
                if (_pieces[i] == null) continue;
                Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
                    mainCamera, _pieces[i].transform.position);
                float distance = (screenPosition - pointerPosition).sqrMagnitude;
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    tile = null;
                    piece = _pieces[i];
                }
            }
        }

        private UICardView TakeCardView()
        {
            if (_pooledCardViews.Count == 0)
                return Instantiate(cardViewPrefab, container);

            int last = _pooledCardViews.Count - 1;
            UICardView cardView = _pooledCardViews[last];
            _pooledCardViews.RemoveAt(last);
            return cardView;
        }

        private void ReturnToPool(UICardView cardView)
        {
            cardView.Release();
            if (!_pooledCardViews.Contains(cardView))
                _pooledCardViews.Add(cardView);
        }

        /// <summary>
        /// 손패 카드들을 중앙 기준으로 균등 정렬하고, 포물선 곡선(-normalized^2 * curveHeight)과 부채꼴 회전각을 적용합니다.
        /// </summary>
        private void RefreshLayout()
        {
            int visibleCount = 0;
            for (int i = 0; i < _cardViews.Count; i++)
            {
                if (_cardViews[i].gameObject.activeSelf)
                    visibleCount++;
            }

            int visibleIndex = 0;
            for (int i = 0; i < _cardViews.Count; i++)
            {
                UICardView cardView = _cardViews[i];
                if (!cardView.gameObject.activeSelf)
                    continue;

                float center = (visibleCount - 1) * 0.5f;
                float offset = visibleIndex - center;
                float normalized = center > 0f ? offset / center : 0f;
                Vector2 position = new(
                    offset * cardSpacing,
                    -normalized * normalized * curveHeight);
                float angle = -normalized * maxFanAngle;

                cardView.SetLayout(position, angle, visibleIndex, animateLayout);
                visibleIndex++;
            }
        }
    }
}
