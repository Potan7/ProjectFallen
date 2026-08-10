using System;
using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using UnityEngine;

namespace Runtime.Game.UI.GamePlay
{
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

        private readonly List<UICardView> _cardViews = new();
        private readonly List<UICardView> _pooledCardViews = new();
        private readonly List<UICardView> _fadingCardViews = new();
        private Predicate<int> _usabilityFilter;
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;

        public void Add(HandCard handCard, CardData card, Action<int> onClicked)
        {
            UICardView cardView = TakeCardView();
            cardView.Setup(handCard, card, onClicked);
            cardView.SetDetailCallbacks(_onDetailRequested, _onDetailClosed);
            cardView.SetUsable(_usabilityFilter == null || _usabilityFilter(handCard.InstanceId));
            _cardViews.Add(cardView);
            RefreshLayout();
        }

        public void Remove(int instanceId)
        {
            for (int i = 0; i < _cardViews.Count; i++)
            {
                UICardView cardView = _cardViews[i];
                if (cardView.InstanceId != instanceId)
                    continue;

                _cardViews.RemoveAt(i);
                RefreshLayout();

                if (!cardView.gameObject.activeSelf)
                {
                    ReturnToPool(cardView);
                    return;
                }

                _fadingCardViews.Add(cardView);
                cardView.FadeOut(() =>
                {
                    _fadingCardViews.Remove(cardView);
                    ReturnToPool(cardView);
                });
                return;
            }
        }

        public void ClearImmediate()
        {
            for (int i = 0; i < _cardViews.Count; i++)
                ReturnToPool(_cardViews[i]);

            for (int i = 0; i < _fadingCardViews.Count; i++)
                ReturnToPool(_fadingCardViews[i]);

            _cardViews.Clear();
            _fadingCardViews.Clear();
            _usabilityFilter = null;
        }

        public void SetUsabilityFilter(Predicate<int> usabilityFilter)
        {
            _usabilityFilter = usabilityFilter;
            for (int i = 0; i < _cardViews.Count; i++)
            {
                UICardView cardView = _cardViews[i];
                cardView.SetUsable(usabilityFilter == null || usabilityFilter(cardView.InstanceId));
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
