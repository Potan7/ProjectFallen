using System;
using System.Collections;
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

        [Header("Emote")]
        [SerializeField] private GameObject emoteWheel;
        [SerializeField] private Button emoteButton;
        [SerializeField] private Image emoteDisplay;
        [SerializeField, Min(0.1f)] private float emoteDuration = 1.5f;

        private Action<int> _onClicked;
        private Action<int> _onEmoteWheelRequested;
        private Action<int> _onEmoteSelected;
        private Coroutine _emoteCoroutine;

        private int _playerId;
        private int _pressedPointerId = InvalidPointerId;

        public int PlayerId => _playerId;

        public void Initialize(
            int playerId,
            string playerName,
            Sprite profileImage,
            Action<int> onClicked,
            Action<int> onEmoteWheelRequested,
            Action<int> onEmoteSelected)
        {
            _playerId = playerId;
            playerNameText.text = playerName;
            if (profileImage != null)
                playerProfileImage.sprite = profileImage;
            _onClicked = onClicked;
            _onEmoteWheelRequested = onEmoteWheelRequested;
            _onEmoteSelected = onEmoteSelected;

            if (emoteButton != null)
                emoteButton.onClick.AddListener(HandleEmoteSelected);
            SetEmoteWheelActive(false);
            if (emoteDisplay != null)
                emoteDisplay.gameObject.SetActive(false);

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
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                _onEmoteWheelRequested?.Invoke(_playerId);
                return;
            }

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

        public void SetEmoteWheelActive(bool isActive)
        {
            if (emoteWheel != null)
                emoteWheel.SetActive(isActive);
        }

        public void ShowEmote()
        {
            if (emoteDisplay == null)
                return;

            if (_emoteCoroutine != null)
                StopCoroutine(_emoteCoroutine);
            _emoteCoroutine = StartCoroutine(ShowEmoteRoutine());
        }

        private void HandleEmoteSelected()
        {
            SetEmoteWheelActive(false);
            _onEmoteSelected?.Invoke(_playerId);
        }

        private IEnumerator ShowEmoteRoutine()
        {
            emoteDisplay.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(emoteDuration);
            emoteDisplay.gameObject.SetActive(false);
            _emoteCoroutine = null;
        }

        private void OnDisable()
        {
            _pressedPointerId = InvalidPointerId;
        }

        private void OnDestroy()
        {
            if (emoteButton != null)
                emoteButton.onClick.RemoveListener(HandleEmoteSelected);
        }
    }
}
