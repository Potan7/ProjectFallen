using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Runtime.Game.UI.Player
{
    public class PlayerProfileView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const int InvalidPointerId = int.MinValue;

        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI playerNameText;
        [SerializeField] private TextMeshProUGUI playerLineText;
        [SerializeField] private Image playerProfileImage;
        [SerializeField] private Image highlightImage;
        [SerializeField] private Image globalTrapIndicator;

        private Action<int> _onClicked;

        private int _playerId;
        private int _pressedPointerId = InvalidPointerId;

        public int PlayerId => _playerId;

        public void Initialize(
            int playerId,
            string playerName,
            Sprite profileImage,
            Action<int> onClicked)
        {
            _playerId = playerId;
            playerNameText.text = playerName;
            if (profileImage != null)
                playerProfileImage.sprite = profileImage;
            _onClicked = onClicked;

            SetPlayerLineText(0);
            SetGlobalTrapCount(0);
            SetHighlightActive(false);
        }

        public void SetHighlightActive(bool isActive)
        {
            highlightImage.gameObject.SetActive(isActive);
        }

        public void SetPlayerLineText(int index)
        {
            playerLineText.SetText("Pos: {0}", index);
        }

        public void SetGlobalTrapCount(int count)
        {
            globalTrapIndicator.gameObject.SetActive(count > 0);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            _pressedPointerId = eventData.pointerId;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            bool isSamePointer =
                eventData.button == PointerEventData.InputButton.Left &&
                eventData.pointerId == _pressedPointerId;

            _pressedPointerId = InvalidPointerId;
            if (!isSamePointer)
                return;

            GameObject releasedObject = eventData.pointerCurrentRaycast.gameObject;
            PlayerProfileView releasedProfile = releasedObject != null
                ? releasedObject.GetComponentInParent<PlayerProfileView>()
                : null;

            // 누른 프로필과 같은 프로필 위에서 뗐을 때만 클릭으로 전달합니다.
            if (releasedProfile == this)
                _onClicked?.Invoke(_playerId);
        }

        private void OnDisable()
        {
            _pressedPointerId = InvalidPointerId;
        }
    }
}
