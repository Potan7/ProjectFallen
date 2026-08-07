using System;
using System.Collections.Generic;
using R3;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using UnityEngine;

namespace Runtime.Game.UI.GamePlay
{
    // 드래프트 후보는 손패와 분리해 화면 중앙에만 표시합니다.
    public sealed class DraftWindowView : MonoBehaviour
    {
        [SerializeField] private UICardView cardViewPrefab;
        [SerializeField] private RectTransform container;
        [SerializeField] private float cardSpacing = 220f;

        private readonly List<UICardView> _activeViews = new();
        private readonly List<UICardView> _pooledViews = new();
        private readonly Subject<int> _onOptionClicked = new();
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;

        public Observable<int> OnOptionClicked => _onOptionClicked;

        public void Show(IReadOnlyList<CardData> candidates)
        {
            Hide();
            float center = (candidates.Count - 1) * 0.5f;
            int baseSiblingIndex = container.childCount - _pooledViews.Count;
            for (int i = 0; i < candidates.Count; i++)
            {
                UICardView cardView = TakeView();
                cardView.Setup(
                    new HandCard(i + 1, candidates[i].namespaceId),
                    candidates[i],
                    OnCardClicked);
                cardView.SetDetailCallbacks(_onDetailRequested, _onDetailClosed);
                cardView.SetLayout(
                    new Vector2((i - center) * cardSpacing, 0f),
                    0f,
                    baseSiblingIndex + i,
                    animate: false);
                _activeViews.Add(cardView);
            }
        }

        public void Hide()
        {
            for (int i = 0; i < _activeViews.Count; i++)
            {
                UICardView cardView = _activeViews[i];
                cardView.Release();
                _pooledViews.Add(cardView);
            }

            _activeViews.Clear();
        }

        public void SetDetailCallbacks(
            Action<CardData> onDetailRequested,
            Action<CardData> onDetailClosed)
        {
            _onDetailRequested = onDetailRequested;
            _onDetailClosed = onDetailClosed;
            for (int i = 0; i < _activeViews.Count; i++)
                _activeViews[i].SetDetailCallbacks(onDetailRequested, onDetailClosed);
        }

        private UICardView TakeView()
        {
            if (_pooledViews.Count == 0)
                return Instantiate(cardViewPrefab, container);

            int last = _pooledViews.Count - 1;
            UICardView cardView = _pooledViews[last];
            _pooledViews.RemoveAt(last);
            return cardView;
        }

        private void OnCardClicked(int optionId)
        {
            _onOptionClicked.OnNext(optionId - 1);
        }

        private void OnDestroy()
        {
            _onOptionClicked.Dispose();
        }
    }
}
