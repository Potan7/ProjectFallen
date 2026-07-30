using System;
using LitMotion;
using LitMotion.Extensions;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Runtime.Game.UI.Common
{
    public class UICardView : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, IPointerExitHandler
    {
        [SerializeField] private Image cardImage;
        [SerializeField] private TextMeshProUGUI cardName;
        [SerializeField] private TextMeshProUGUI cardDescription;

        private Action<int> _onClicked;
        private readonly Vector3 _endScale = new Vector3(1.1f, 1.1f, 1.1f);

        public CardData cardData;
        public int InstanceId { get; private set; }
        public string NamespaceId { get; private set; }

        public void Setup(HandCard handCard, CardData card, Action<int> onClicked)
        {
            cardData = card;
            InstanceId = handCard.InstanceId;
            NamespaceId = handCard.NamespaceId;

            cardImage.sprite = card.cardImage;
            cardName.text = card.cardName;
            cardDescription.text = card.cardDescription;

            _onClicked = onClicked;
            gameObject.SetActive(true);
        }

        public void Release()
        {
            gameObject.SetActive(false);
            _onClicked = null;
            cardData = null;
            InstanceId = 0;
            NamespaceId = null;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            LMotion.Create(Vector3.one, _endScale, 0.1f)
                .BindToLocalScale(transform)
                .AddTo(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            _onClicked?.Invoke(InstanceId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            LMotion.Create(_endScale, Vector3.one, 0.1f)
                .BindToLocalScale(transform)
                .AddTo(this);
        }
    }
}
