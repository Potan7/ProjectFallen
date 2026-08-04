using System;
using System.Collections.Generic;
using Cysharp.Text;
using R3;
using Runtime.Game.Card;
using Runtime.Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    // 데이터를 UI에 업데이트하는 클래스
    public class GameUIView : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI playerIdText;
        [SerializeField] private TextMeshProUGUI currentPlayerIdText;
        [SerializeField] private TextMeshProUGUI diceResultText;
        [SerializeField] private TextMeshProUGUI cardUseAnnouncementText;
        [SerializeField] private Button rollDiceButton;

        [Header("Card")]
        [SerializeField] private UICardView cardViewPrefab;
        [SerializeField] private RectTransform hand;
        
        private readonly List<UICardView> _cardViews = new List<UICardView>();
        private readonly List<UICardView> _pooledCardViews = new List<UICardView>();
        private Action<int> _cachedCardClickHandler;

        // public event Action OnRollDiceClicked;
        public Observable<Unit> OnRollDiceClicked => rollDiceButton.onClick.AsObservable();
        private readonly Subject<int> _onCardClickedSubject = new Subject<int>();
        public Observable<int> OnCardClicked => _onCardClickedSubject.AsObservable();
        
        private int _playerId;
        private int _shownCardPlayId;
        
        private void Awake()
        {
            _cachedCardClickHandler = OnClickCard;
            if (cardUseAnnouncementText != null)
                cardUseAnnouncementText.gameObject.SetActive(false);
        }

        public void UpdateCurrentPlayer(int playerId)
        {
            currentPlayerIdText.SetText(ZString.Format("Current Player: {0}", playerId));

            bool isPlayerTurn = playerId == _playerId;
            rollDiceButton.interactable = isPlayerTurn;
        }

        public void UpdateDiceResultText(int result)
        {
            diceResultText.SetText(ZString.Format("Dice: {0}", result));
        }

        public void DisableGameInput()
        {
            rollDiceButton.interactable = false;
        }

        public void ShowCardUseAnnouncement(
            int cardPlayId,
            int playerId,
            string cardName)
        {
            _shownCardPlayId = cardPlayId;
            if (cardUseAnnouncementText != null)
            {
                cardUseAnnouncementText.SetText(
                    ZString.Format("Player {0}: {1}", playerId, cardName));
                cardUseAnnouncementText.gameObject.SetActive(true);
            }

            Debug.Log($"[CardUse] Player {playerId} used {cardName}.");
        }

        public void HideCardUseAnnouncement(int cardPlayId)
        {
            if (cardPlayId != _shownCardPlayId)
                return;

            if (cardUseAnnouncementText != null)
                cardUseAnnouncementText.gameObject.SetActive(false);
            _shownCardPlayId = 0;
        }

        public void SetPlayerId(int playerId)
        {
            _playerId = playerId;
            playerIdText.SetText(ZString.Format("Player ID: {0}", playerId));
        }

        public void AddHandCard(HandCard handCard, CardData card)
        {
            UICardView cardView;
            if (_pooledCardViews.Count == 0)
            {
                cardView = Instantiate(cardViewPrefab, hand);
            }
            else
            {
                int last = _pooledCardViews.Count - 1;
                cardView = _pooledCardViews[last];
                _pooledCardViews.RemoveAt(last);
                
                cardView.transform.SetAsLastSibling();
            }
            
            cardView.Setup(handCard, card, _cachedCardClickHandler);
            
            _cardViews.Add(cardView);
        }

        public void RemoveHandCard(int instanceId)
        {
            for (int i = 0; i < _cardViews.Count; i++)
            {
                if (_cardViews[i].InstanceId != instanceId) continue;
                
                UICardView cardView = _cardViews[i];
                
                _cardViews.RemoveAt(i);
                cardView.Release();
                _pooledCardViews.Add(cardView);
                break;
            }
        }

        private void OnClickCard(int instanceId)
        {
            _onCardClickedSubject.OnNext(instanceId);
        }

        private void OnDestroy()
        {
            _onCardClickedSubject.Dispose();
        }
    }
}
