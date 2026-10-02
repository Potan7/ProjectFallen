using System;
using System.Threading;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class CardDetailView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private Image cardImage;
        [SerializeField] private TextMeshProUGUI cardNameText;
        [SerializeField] private TextMeshProUGUI cardMetadataText;
        [SerializeField] private TextMeshProUGUI cardDescriptionText;
        [SerializeField, Min(0f)] private float hoverDelay = 0.4f;

        private CancellationTokenSource _showCts;
        private CardData _pendingCard;
        private CardData _shownCard;

        private void Awake()
        {
            panel.alpha = 0;
        }

        public void Show(CardData card)
        {
            if (card == null)
                return;

            CancelPendingShow();
            _pendingCard = card;
            _showCts = new CancellationTokenSource();
            ShowCardAfterDelayAsync(card, _showCts.Token).Forget();
        }

        public void Hide(CardData card)
        {
            if (_pendingCard == card)
                CancelPendingShow();

            // 이전 카드의 Exit가 새 카드의 상세창을 닫지 않도록 표시 대상을 확인합니다.
            if (_shownCard != card)
                return;

            _shownCard = null;
            panel.alpha = 0;
        }

        private async UniTaskVoid ShowCardAfterDelayAsync(
            CardData card,
            CancellationToken cancellationToken)
        {
            if (!await WaitForHoverDelayAsync(cancellationToken))
                return;

            if (_pendingCard != card)
                return;

            _pendingCard = null;
            _shownCard = card;
            cardImage.sprite = card.cardImage;
            // cardImage.enabled = card.cardImage != null;
            cardNameText.SetText(card.cardName);
            
            cardMetadataText.SetTextFormat("Category: {0}\nType: {1}\n\n", card.category, card.cardType);
            
            if (!string.IsNullOrWhiteSpace(card.cardDetailedDescription))
            {
                cardDescriptionText.SetTextFormat("{0}\n{1}", card.cardDescription, card.cardDetailedDescription);
            }
            else
            {
                cardDescriptionText.SetText(card.cardDescription);
            }

            panel.alpha = 1;
        }

        private async UniTask<bool> WaitForHoverDelayAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                await UniTask.Delay(
                    TimeSpan.FromSeconds(hoverDelay),
                    ignoreTimeScale: true,
                    cancellationToken: cancellationToken);
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        private void CancelPendingShow()
        {
            _showCts?.Cancel();
            _showCts?.Dispose();
            _showCts = null;
            _pendingCard = null;
        }

        private void OnDestroy()
        {
            CancelPendingShow();
        }
    }
}
