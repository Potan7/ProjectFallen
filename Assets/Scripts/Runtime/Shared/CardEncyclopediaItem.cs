using System;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Shared
{
    public sealed class CardEncyclopediaItem : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image cardImage;
        [SerializeField] private TMP_Text cardName;
        [SerializeField] private TMP_Text cardDescription;
        private Action<CardData> _onSelected;
        public CardData Card { get; private set; }

        private void Awake() => button.onClick.AddListener(Select);

        public void Bind(CardData card, Action<CardData> onSelected)
        {
            Card = card;
            _onSelected = onSelected;
            cardImage.sprite = card.cardImage;
            cardImage.enabled = card.cardImage != null;
            cardName.text = card.cardName;
            cardDescription.text = card.cardDescription;
            bool hasImage = card.cardImage != null;
            cardName.rectTransform.anchoredPosition = new Vector2(0, hasImage ? -18 : 90);
            cardDescription.rectTransform.anchoredPosition = new Vector2(0, hasImage ? -92 : -40);
            cardDescription.rectTransform.sizeDelta = new Vector2(230, hasImage ? 88 : 170);
        }

        public void SetSelected(bool selected)
        {
            var colors = button.colors;
            colors.normalColor = selected ? new Color(1f, 0.85f, 0.55f) : Color.white;
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
        }

        private void Select() => _onSelected?.Invoke(Card);
        private void OnDestroy() => button.onClick.RemoveListener(Select);
    }
}
