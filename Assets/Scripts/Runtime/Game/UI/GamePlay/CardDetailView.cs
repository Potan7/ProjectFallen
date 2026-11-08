using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class CardDetailView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private UICardView enlargedCard;
        [SerializeField] private TextMeshProUGUI cardNameText;
        [SerializeField] private TextMeshProUGUI cardMetadataText;
        [SerializeField] private TextMeshProUGUI cardDescriptionText;
        [SerializeField, Min(1f)] private float cardScale = 2.4f;

        private CardData _shownCard;

        private void Awake()
        {
            panel.alpha = 0;
            // 원본 카드의 포인터 판정을 유지해 확대뷰가 입력을 가로채지 않습니다.
            panel.interactable = false;
            panel.blocksRaycasts = false;
        }

        public void Show(CardData card)
        {
            if (card == null || !isActiveAndEnabled)
                return;

            _shownCard = card;
            enlargedCard.Setup(new HandCard(0, card.namespaceId), card, null);
            enlargedCard.SetHoverAnimationEnabled(false);
            enlargedCard.transform.localScale = Vector3.one * cardScale;
            cardNameText.text = card.cardName;
            string[] categories = { "일반", "함정", "카운터", "와일드" };
            cardMetadataText.text = categories[(int)card.cardType];
            cardDescriptionText.text = string.IsNullOrWhiteSpace(card.cardDetailedDescription)
                ? card.cardDescription
                : $"{card.cardDescription}\n\n{card.cardDetailedDescription}";
            transform.SetAsLastSibling();
            panel.alpha = 1;
        }

        public void ShowWithContext(CardData card, string summary)
        {
            if (card == null || !isActiveAndEnabled)
                return;

            Show(card);
            if (!string.IsNullOrEmpty(summary))
                cardDescriptionText.text = $"{summary.Replace("<", "<noparse><</noparse>")}\n\n{cardDescriptionText.text}";
        }

        public void Hide(CardData card)
        {
            // 이전 카드의 Exit가 새 카드의 확대뷰를 닫지 않도록 합니다.
            if (_shownCard != card)
                return;

            _shownCard = null;
            panel.alpha = 0;
            enlargedCard.Release();
        }

        private void Update()
        {
            if (_shownCard != null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Hide(_shownCard);
        }

        private void OnDisable()
        {
            if (_shownCard != null)
                Hide(_shownCard);
        }
    }
}
