using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Runtime.Game.UI.GamePlay;

namespace Runtime.Game.Board
{
    /// <summary>
    /// 타일 슬롯 하나에 대응하는 오브젝트를 나타내는 클래스입니다.
    /// </summary>
    public class TileObject : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerMoveHandler, IPointerExitHandler
    {
        [SerializeField] private MeshRenderer tileRenderer;
        [SerializeField] private GameObject trapIndicator;
        [SerializeField] private GameObject secretTrapIndicator;
        [SerializeField] private GameObject effectRangeIndicator;

        private const int InvalidPointerId = int.MinValue;
        private const float TrapCardSpacing = 0.37f;

        private Action<TileObject> _onClicked;
        private Action<TrapCardDisplayData> _onTrapHovered;
        private Action<TrapCardDisplayData> _onTrapExited;
        private readonly List<GameObject> _trapCards = new();
        private readonly List<TrapCardDisplayData> _trapCardData = new();
        private int _pressedPointerId = InvalidPointerId;
        private int _trapIndicatorCount;
        private int _secretTrapIndicatorCount;
        private Vector3 _trapCardBasePosition;
        private int _hoveredTrapIndex = -1;
        private GameObject _slotMarker;

        public int PlayerId { get; private set; } = -1;
        public int TileIndex { get; private set; } = -1;
        public BoardSlotDefinition Slot { get; private set; }

        public void SetEffectRangeVisible(bool visible)
        {
            if (effectRangeIndicator != null)
                effectRangeIndicator.SetActive(visible);
        }

        public void SetFootprint(float width, float depth)
        {
            // 프리팹의 실제 메시 크기에 맞춰 간격과 발판 외곽을 일치시키고, 블록 경계가 보이도록 작은 베벨 간격을 둡니다.
            const float tileGap = 0.05f;
            float targetWidth = Mathf.Max(0.1f, width - tileGap);
            float targetDepth = Mathf.Max(0.1f, depth - tileGap);
            Vector3 meshSize = tileRenderer.localBounds.size;
            Vector3 meshScale = tileRenderer.transform.lossyScale;
            Vector3 scale = transform.localScale;
            scale.x *= targetWidth / (meshSize.x * Mathf.Abs(meshScale.x));
            scale.z *= targetDepth / (meshSize.z * Mathf.Abs(meshScale.z));
            transform.localScale = scale;
        }
        
        public void Initialize(
            int playerId,
            int tileIndex,
            BoardSlotDefinition slot,
            Action<TileObject> onClicked,
            Action<TrapCardDisplayData> onTrapHovered,
            Action<TrapCardDisplayData> onTrapExited)
        {
            PlayerId = playerId;
            TileIndex = tileIndex;
            Slot = slot;
            _onClicked = onClicked;
            _onTrapHovered = onTrapHovered;
            _onTrapExited = onTrapExited;

            _trapIndicatorCount = 0;
            _secretTrapIndicatorCount = 0;
            SetTrapCardCount(0);
            if (_slotMarker != null)
                Destroy(_slotMarker);
            if (slot?.MarkerPrefab != null)
            {
                Transform source = slot.MarkerPrefab.transform;
                _slotMarker = Instantiate(slot.MarkerPrefab,
                    transform.position + Vector3.up * 0.06f,
                    transform.rotation * source.localRotation, transform);
                // 꼭짓점 스트립이 늘어나도 표식 자체의 모양은 동일하게 유지합니다.
                Vector3 parentScale = transform.lossyScale;
                _slotMarker.transform.localScale = new Vector3(
                    source.localScale.x / Mathf.Abs(parentScale.x),
                    source.localScale.y / Mathf.Abs(parentScale.y),
                    source.localScale.z / Mathf.Abs(parentScale.z));

                // 레인 바닥색은 유지하고 표식 색으로 슬롯 효과를 구분합니다.
                var markerColor = new MaterialPropertyBlock();
                foreach (MeshRenderer renderer in _slotMarker.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.GetPropertyBlock(markerColor);
                    markerColor.SetColor(BaseColorId, slot.DisplayColor);
                    markerColor.SetColor(ColorId, slot.DisplayColor);
                    renderer.SetPropertyBlock(markerColor);
                }
            }
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _sharedPropBlock;

        public void SetTileColor(Color color)
        {
            if (tileRenderer == null)
                return;

            _sharedPropBlock ??= new MaterialPropertyBlock();
            tileRenderer.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetColor(BaseColorId, color);
            _sharedPropBlock.SetColor(ColorId, color);
            tileRenderer.SetPropertyBlock(_sharedPropBlock);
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
            }
            else
            {
                _trapIndicatorCount = Mathf.Max(
                    0,
                    _trapIndicatorCount + (visible ? 1 : -1));
            }

            SetTrapCardCount(_trapIndicatorCount + _secretTrapIndicatorCount);
        }

        public void UpsertTrapCard(TrapCardDisplayData trap)
        {
            for (int i = 0; i < _trapCardData.Count; i++)
            {
                if (_trapCardData[i].InstanceId != trap.InstanceId)
                    continue;

                // 공개 정보 RPC가 늦게 도착해도 소유자에게 먼저 온 카드 ID를 지우지 않습니다.
                if (string.IsNullOrWhiteSpace(trap.CardNamespaceId) &&
                    !string.IsNullOrWhiteSpace(_trapCardData[i].CardNamespaceId))
                {
                    return;
                }

                _trapCardData[i] = trap;
                return;
            }

            _trapCardData.Add(trap);
            SetTrapCardCount(_trapCardData.Count);
        }

        public void RemoveTrapCard(int instanceId)
        {
            for (int i = 0; i < _trapCardData.Count; i++)
            {
                if (_trapCardData[i].InstanceId != instanceId)
                    continue;

                if (_hoveredTrapIndex == i)
                    ClearTrapHover();
                _trapCardData.RemoveAt(i);
                SetTrapCardCount(_trapCardData.Count);
                return;
            }
        }

        public bool TryGetTrapCardTransform(out Transform trapCardTransform)
        {
            for (int i = 0; i < _trapCards.Count; i++)
            {
                if (_trapCards[i].activeInHierarchy)
                {
                    trapCardTransform = _trapCards[i].transform;
                    return true;
                }
            }

            trapCardTransform = null;
            return false;
        }

        /// <summary>
        /// 다음 트랩 카드가 배치될 위치의 Transform을 반환합니다.
        /// </summary>
        public Transform GetTrapPlacementTransform()
        {
            if (trapIndicator == null)
                return transform;

            int count = _trapCardData.Count;
            SetTrapCardCount(count + 1);
            Transform target = _trapCards[count].transform;
            Vector3 position = target.localPosition;
            SetTrapCardCount(count);
            target.localPosition = position;
            return target;
        }

        public void ClearTrapIndicators()
        {
            ClearTrapHover();
            _trapCardData.Clear();
            _trapIndicatorCount = 0;
            _secretTrapIndicatorCount = 0;
            SetTrapCardCount(0);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            GameObject hoveredObject = eventData.pointerCurrentRaycast.gameObject;
            int trapIndex = -1;
            for (int i = 0; i < _trapCardData.Count && i < _trapCards.Count; i++)
            {
                if (_trapCards[i] == hoveredObject)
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
            _onTrapHovered?.Invoke(_trapCardData[trapIndex]);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            ClearTrapHover();
        }

        private void ClearTrapHover()
        {
            if (_hoveredTrapIndex >= 0 && _hoveredTrapIndex < _trapCardData.Count)
                _onTrapExited?.Invoke(_trapCardData[_hoveredTrapIndex]);
            _hoveredTrapIndex = -1;
        }

        private void SetTrapCardCount(int count)
        {
            if (trapIndicator == null)
                return;

            if (_trapCards.Count == 0)
            {
                _trapCardBasePosition = trapIndicator.transform.localPosition;
                _trapCards.Add(trapIndicator);
                if (secretTrapIndicator != null && secretTrapIndicator != trapIndicator)
                    _trapCards.Add(secretTrapIndicator);
            }

            while (_trapCards.Count < count)
            {
                GameObject card = Instantiate(trapIndicator, trapIndicator.transform.parent);
                card.name = $"TrapCardBack ({_trapCards.Count + 1})";
                _trapCards.Add(card);
            }

            float startX = _trapCardBasePosition.x - (count - 1) * TrapCardSpacing * 0.5f;
            for (int i = 0; i < _trapCards.Count; i++)
            {
                _trapCards[i].transform.localPosition = new Vector3(
                    startX + TrapCardSpacing * i,
                    _trapCardBasePosition.y,
                    _trapCardBasePosition.z);
                _trapCards[i].SetActive(i < count);
            }
        }

        private void OnDisable()
        {
            ClearTrapHover();
            _pressedPointerId = InvalidPointerId;
        }
    }
}
