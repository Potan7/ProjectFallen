using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Runtime.Game.Board
{
    /// <summary>
    /// 타일 슬롯 하나에 대응하는 오브젝트를 나타내는 클래스입니다.
    /// </summary>
    public class TileObject : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private SpriteRenderer tileSpriteRenderer;
        [SerializeField] private GameObject trapIndicator;
        [SerializeField] private GameObject secretTrapIndicator;

        private const int InvalidPointerId = int.MinValue;

        private Action<TileObject> _onClicked;
        private int _pressedPointerId = InvalidPointerId;
        private int _trapIndicatorCount;
        private int _secretTrapIndicatorCount;

        public int PlayerId { get; private set; } = -1;
        public int TileIndex { get; private set; } = -1;
        public BoardSlotDefinition Slot { get; private set; }
        
        public void Initialize(
            int playerId,
            int tileIndex,
            BoardSlotDefinition slot,
            Action<TileObject> onClicked)
        {
            PlayerId = playerId;
            TileIndex = tileIndex;
            Slot = slot;
            _onClicked = onClicked;

            _trapIndicatorCount = 0;
            _secretTrapIndicatorCount = 0;
            if (trapIndicator != null)
                trapIndicator.SetActive(false);
            if (secretTrapIndicator != null)
                secretTrapIndicator.SetActive(false);
        }

        public void SetTileColor(Color color)
        {
            if (tileSpriteRenderer != null)
                tileSpriteRenderer.color = color;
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
            TileObject releasedTile = releasedObject != null
                ? releasedObject.GetComponentInParent<TileObject>()
                : null;

            // 누른 타일과 뗀 타일이 같을 때만 클릭으로 전달합니다.
            if (releasedTile == this)
                _onClicked?.Invoke(this);
        }

        public void SetTrapIndicatorVisible(bool visible, bool isSecret)
        {
            if (isSecret)
            {
                _secretTrapIndicatorCount = Mathf.Max(
                    0,
                    _secretTrapIndicatorCount + (visible ? 1 : -1));
                if (secretTrapIndicator != null)
                    secretTrapIndicator.SetActive(_secretTrapIndicatorCount > 0);
                return;
            }

            // 같은 타일에 함정이 겹치면 마지막 함정이 사라질 때까지 표시를 유지합니다.
            _trapIndicatorCount = Mathf.Max(
                0,
                _trapIndicatorCount + (visible ? 1 : -1));
            if (trapIndicator != null)
                trapIndicator.SetActive(_trapIndicatorCount > 0);
        }

        private void OnDisable()
        {
            _pressedPointerId = InvalidPointerId;
        }
    }
}
