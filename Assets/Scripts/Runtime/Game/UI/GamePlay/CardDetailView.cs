using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class CardDetailView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Image cardImage;
        [SerializeField] private TextMeshProUGUI cardNameText;
        [SerializeField] private TextMeshProUGUI cardDescriptionText;

        private CardData _shownCard;

        private void Awake()
        {
            panel.SetActive(false);
        }

        public void Show(CardData card)
        {
            if (card == null)
                return;

            _shownCard = card;
            cardImage.sprite = card.cardImage;
            cardNameText.text = card.cardName;
            cardDescriptionText.text = card.cardDescription;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        public void Hide(CardData card)
        {
            // 겹친 카드 사이를 빠르게 이동할 때 이전 카드의 Exit가 새 상세창을 닫지 않게 합니다.
            if (_shownCard != card)
                return;

            _shownCard = null;
            panel.SetActive(false);
        }
    }
}
