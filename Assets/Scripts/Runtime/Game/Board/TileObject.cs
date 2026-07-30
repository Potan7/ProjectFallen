using UnityEngine;
using UnityEngine.EventSystems;

namespace Runtime.Game.Board
{
    /// <summary>
    /// 타일 슬롯 하나에 대응하는 오브젝트를 나타내는 클래스입니다.
    /// </summary>
    public class TileObject : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const int InvalidPointerId = int.MinValue;

        private IBoardTileClickHandler _clickHandler;
        private int _pressedPointerId = InvalidPointerId;

        public int PlayerId { get; private set; } = -1;
        public int TileIndex { get; private set; } = -1;
        
        public void Initialize(
            int playerId,
            int tileIndex,
            IBoardTileClickHandler clickHandler)
        {
            PlayerId = playerId;
            TileIndex = tileIndex;
            _clickHandler = clickHandler;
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
                _clickHandler?.HandleTileClick(this);
        }

        private void OnDisable()
        {
            _pressedPointerId = InvalidPointerId;
        }
    }
}
