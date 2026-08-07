using Cysharp.Text;
using Potan.CoreUtils;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Game.UI.GamePlay
{
    public sealed class CardUseWindowView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI announcementText;
        [SerializeField] private Button noResponseButton;
        [SerializeField] private TextMeshProUGUI noResponseButtonText;

        private int _shownCardPlayId;

        public Observable<Unit> OnNoResponseClicked => noResponseButton.onClick.AsObservable();

        private void Awake()
        {
            announcementText.gameObject.SetActive(false);
            noResponseButton.gameObject.SetActive(false);
        }

        public void Show(
            int cardPlayId,
            int playerId,
            string cardName,
            bool canRespond,
            bool isTrapTrigger = false)
        {
            _shownCardPlayId = cardPlayId;
            // 함정 발동은 일반 카드 사용과 구분해 대응 이유를 바로 알 수 있게 합니다.
            announcementText.SetText(isTrapTrigger
                ? ZString.Format("Player {0} triggered trap: {1}", playerId, cardName)
                : ZString.Format("Player {0}: {1}", playerId, cardName));
            announcementText.gameObject.SetActive(true);
            noResponseButton.gameObject.SetActive(canRespond);
            noResponseButton.interactable = canRespond;

            DevLog.Log(isTrapTrigger
                ? $"[Trap] Player {playerId} triggered {cardName}."
                : $"[CardUse] Player {playerId} used {cardName}.");
        }

        public void Hide(int cardPlayId)
        {
            if (cardPlayId != _shownCardPlayId)
                return;

            announcementText.gameObject.SetActive(false);
            noResponseButton.gameObject.SetActive(false);
            _shownCardPlayId = 0;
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
    }
}
