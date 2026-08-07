using System;
using Cysharp.Text;
using Potan.CoreUtils;
using R3;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class CardUseWindowView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private TextMeshProUGUI announcementText;
        [SerializeField] private Button noResponseButton;
        [SerializeField] private TextMeshProUGUI noResponseButtonText;

        private int _shownCardPlayId;
        private CardData _shownCard;
        private Action<CardData> _onDetailRequested;
        private Action<CardData> _onDetailClosed;
        private bool _isPointerInside;

        public Observable<Unit> OnNoResponseClicked => noResponseButton.onClick.AsObservable();

        private void Awake()
        {
            announcementText.gameObject.SetActive(false);
            noResponseButton.gameObject.SetActive(false);
        }

        public void Show(
            int cardPlayId,
            int playerId,
            CardData card,
            bool canRespond,
            bool isTrapTrigger = false)
        {
            _shownCardPlayId = cardPlayId;
            if (_isPointerInside)
                _onDetailClosed?.Invoke(_shownCard);

            _shownCard = card;
            if (_isPointerInside)
                _onDetailRequested?.Invoke(_shownCard);

            // 함정 발동은 일반 카드 사용과 구분해 대응 이유를 바로 알 수 있게 합니다.
            announcementText.SetText(isTrapTrigger
                ? ZString.Format("Player {0} triggered trap: {1}", playerId, card.cardName)
                : ZString.Format("Player {0}: {1}", playerId, card.cardName));
            announcementText.gameObject.SetActive(true);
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

            CloseDetail();
            announcementText.gameObject.SetActive(false);
            noResponseButton.gameObject.SetActive(false);
            _shownCardPlayId = 0;
            _shownCard = null;
        }
        
        public void UpdateNoResponseButtonText(int remainingSeconds)
        {
            noResponseButtonText.SetText("Skip ({0})", remainingSeconds);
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
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_shownCard == null)
                return;

            _isPointerInside = true;
            _onDetailRequested?.Invoke(_shownCard);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            CloseDetail();
        }

        private void CloseDetail()
        {
            if (!_isPointerInside)
                return;

            _isPointerInside = false;
            _onDetailClosed?.Invoke(_shownCard);
        }
    }
}
