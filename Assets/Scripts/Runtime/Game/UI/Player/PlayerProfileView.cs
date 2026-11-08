using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Runtime.Game.UI.GamePlay;
using Runtime.Game.Card;

namespace Runtime.Game.UI.Player
{
    public class PlayerProfileView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerMoveHandler, IPointerExitHandler
    {
        private const int InvalidPointerId = int.MinValue;
        private const float TrapCardSpacing = 28f;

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
        private readonly List<Image> _globalTrapCards = new();
        private readonly List<TrapCardDisplayData> _globalTrapData = new();
        private Action<TrapCardDisplayData> _onTrapHovered;
        private Action<TrapCardDisplayData> _onTrapExited;
        private Coroutine _emoteCoroutine;
        private Vector2 _globalTrapCardBasePosition;
        private Sprite _trapCardBackSprite;
        private Color _trapCardBackColor;

        private int _playerId;
        private string _playerName;
        private bool _isLocalPlayer;
        private bool _isCurrentTurn;
        private int _pressedPointerId = InvalidPointerId;
        private int _hoveredTrapIndex = -1;

        public int PlayerId => _playerId;
        public Image ProfileImage => playerProfileImage;
        public RectTransform CardTransferAnchor => playerProfileImage.rectTransform;

        public void Initialize(
            int playerId,
            string playerName,
            Color playerColor,
            Sprite profileImage,
            Action<int> onClicked,
            Action<int> onEmoteWheelRequested,
            Action<int> onEmoteSelected,
            Action<TrapCardDisplayData> onTrapHovered,
            Action<TrapCardDisplayData> onTrapExited)
        {
            _playerId = playerId;
            _playerName = playerName;
            if (playerProfileImage != null)
            {
                if (profileImage != null)
                    playerProfileImage.sprite = profileImage;
                playerProfileImage.color = playerColor.a > 0f ? playerColor : Color.white;
                playerProfileImage.gameObject.SetActive(true);
            }
            _onClicked = onClicked;
            _onEmoteWheelRequested = onEmoteWheelRequested;
            _onEmoteSelected = onEmoteSelected;
            _onTrapHovered = onTrapHovered;
            _onTrapExited = onTrapExited;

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
            _isCurrentTurn = isActive;
            highlightImage.gameObject.SetActive(isActive);
            RefreshPlayerName();
        }

        public void SetLocalPlayer(bool isLocalPlayer)
        {
            _isLocalPlayer = isLocalPlayer;
            RefreshPlayerName();
        }

        private void RefreshPlayerName()
        {
            string localTag = _isLocalPlayer ? " <color=#9AE8FF>[나]</color>" : "";
            string turnTag = _isCurrentTurn ? "\n<size=78%><color=#FFD86B>[현재 턴]</color></size>" : "";
            playerNameText.richText = true;
            playerNameText.SetText($"{_playerName}{localTag}{turnTag}");
        }

        public void SetPlayerLineText(int index)
        {
            playerLineText.SetText("Pos: {0}", index);
        }

        public void SetGlobalTrapCount(int count)
        {
            if (globalTrapIndicator == null)
                return;

            count = Mathf.Max(0, count);
            if (_globalTrapCards.Count == 0)
            {
                _globalTrapCardBasePosition = globalTrapIndicator.rectTransform.anchoredPosition;
                _trapCardBackSprite = globalTrapIndicator.sprite;
                _trapCardBackColor = globalTrapIndicator.color;
                _globalTrapCards.Add(globalTrapIndicator);
            }

            while (_globalTrapCards.Count < count)
            {
                Image card = Instantiate(globalTrapIndicator, globalTrapIndicator.transform.parent);
                card.name = $"GlobalTrapCardBack ({_globalTrapCards.Count + 1})";
                _globalTrapCards.Add(card);
            }

            float startX = _globalTrapCardBasePosition.x - (count - 1) * TrapCardSpacing * 0.5f;
            for (int i = 0; i < _globalTrapCards.Count; i++)
            {
                _globalTrapCards[i].rectTransform.anchoredPosition = new Vector2(
                    startX + TrapCardSpacing * i,
                    _globalTrapCardBasePosition.y);
                _globalTrapCards[i].gameObject.SetActive(i < count);
            }
        }

        public void SetGlobalTraps(IReadOnlyList<TrapCardDisplayData> traps, ICardDatabase cardDatabase)
        {
            ClearTrapHover();
            _globalTrapData.Clear();
            if (traps != null)
            {
                for (int i = 0; i < traps.Count; i++)
                    _globalTrapData.Add(traps[i]);
            }

            SetGlobalTrapCount(_globalTrapData.Count);
            for (int i = 0; i < _globalTrapData.Count && i < _globalTrapCards.Count; i++)
            {
                TrapCardDisplayData data = _globalTrapData[i];
                Image card = _globalTrapCards[i];
                CardData revealed = data.IsPersistentEffect ? cardDatabase.GetCardData(data.CardNamespaceId) : null;
                card.sprite = revealed?.cardImage != null ? revealed.cardImage : _trapCardBackSprite;
                card.color = data.IsPersistentEffect && revealed?.cardImage == null
                    ? new Color(0.55f, 0.95f, 1f) : _trapCardBackColor;
                TMP_Text label = card.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.gameObject.SetActive(data.IsPersistentEffect);
                    label.SetText(revealed?.cardName ?? data.CardNamespaceId);
                }
            }
        }

        public Transform GetTrapPlacementTransform()
        {
            if (globalTrapIndicator == null)
                return null;

            int count = _globalTrapData.Count;
            SetGlobalTrapCount(count + 1);
            RectTransform target = _globalTrapCards[count].rectTransform;
            Vector2 position = target.anchoredPosition;
            SetGlobalTrapCount(count);
            target.anchoredPosition = position;
            return target;
        }

        public void SetRaceProgress(int position, int gap)
        {
            playerLineText.richText = true;
            string rankStatus = gap == 0
                ? "<color=#8C3B10><b>[선두]</b></color>"
                : $"<color=#5A4232>선두와 -{gap}칸</color>";
            playerLineText.SetText($"<b>{position + 1}칸</b>\n<size=86%>{rankStatus}</size>");
        }

        public bool TryGetTrapCardTransform(out Transform trapCardTransform)
        {
            for (int i = 0; i < _globalTrapCards.Count; i++)
            {
                if (_globalTrapCards[i].gameObject.activeInHierarchy)
                {
                    trapCardTransform = _globalTrapCards[i].transform;
                    return true;
                }
            }

            trapCardTransform = null;
            return false;
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            GameObject hoveredObject = eventData.pointerCurrentRaycast.gameObject;
            int trapIndex = -1;
            for (int i = 0; i < _globalTrapData.Count && i < _globalTrapCards.Count; i++)
            {
                if (_globalTrapCards[i].gameObject == hoveredObject)
                {
                    trapIndex = i;
                    break;
                }
            }

            if (trapIndex == _hoveredTrapIndex)
                return;

            ClearTrapHover();
            if (trapIndex < 0)
                return;

            _hoveredTrapIndex = trapIndex;
            _onTrapHovered?.Invoke(_globalTrapData[trapIndex]);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ClearTrapHover();
        }

        private void ClearTrapHover()
        {
            if (_hoveredTrapIndex >= 0 && _hoveredTrapIndex < _globalTrapData.Count)
                _onTrapExited?.Invoke(_globalTrapData[_hoveredTrapIndex]);
            _hoveredTrapIndex = -1;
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
            ClearTrapHover();
            _pressedPointerId = InvalidPointerId;
        }

        private void OnDestroy()
        {
            if (emoteButton != null)
                emoteButton.onClick.RemoveListener(HandleEmoteSelected);
        }
    }
}
