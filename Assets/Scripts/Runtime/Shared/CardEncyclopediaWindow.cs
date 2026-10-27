using VContainer;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Runtime.Game.Card;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Runtime.Shared
{
    public sealed class CardEncyclopediaWindow : MonoBehaviour
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button[] filterButtons;
        [SerializeField] private ScrollRect cardScroll;
        [SerializeField] private CardEncyclopediaItem itemPrefab;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Image detailImage;
        [SerializeField] private TMP_Text detailName;
        [SerializeField] private TMP_Text detailType;
        [SerializeField] private TMP_Text detailDescription;
        [SerializeField] private ScrollRect detailScroll;
        private readonly List<CardData> _cards = new();
        private readonly List<CardEncyclopediaItem> _items = new();
        [Inject] private CardCatalogService _catalog;
        private CardData _selectedCard;
        private bool _isLoading;
        private bool _isLoaded;
        private int _filter = -1;
        public bool HandleEscape { get; set; } = true;
        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            closeButton.onClick.AddListener(Close);
            for (int i = 0; i < filterButtons.Length; i++)
            {
                int filter = i - 1;
                filterButtons[i].onClick.AddListener(() => SetFilter(filter));
            }
        }

        private void OnEnable() => GetComponent<Canvas>().overrideSorting = true;

        public void Open()
        {
            gameObject.SetActive(true);
            if (_isLoaded) SetFilter(_filter);
            else if (!_isLoading) LoadCardsAsync().Forget();
            closeButton.Select();
        }

        public void Close() => gameObject.SetActive(false);

        private void Update()
        {
            if (HandleEscape && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        private async UniTask LoadCardsAsync()
        {
            _isLoading = true;
            statusText.text = "카드 정보를 불러오는 중입니다…";
            try
            {
                await UniTask.WaitUntil(() => _catalog.IsReady, cancellationToken: destroyCancellationToken);
                if (!_catalog.IsValid) throw new InvalidOperationException(_catalog.Error);
                _cards.AddRange(_catalog.Cards);
                _cards.Sort((left, right) =>
                {
                    int type = left.cardType.CompareTo(right.cardType);
                    return type != 0 ? type : string.Compare(left.cardName, right.cardName, StringComparison.Ordinal);
                });
                foreach (CardData card in _cards)
                {
                    var item = Instantiate(itemPrefab, cardScroll.content);
                    item.Bind(card, ShowDetail);
                    _items.Add(item);
                }
                _isLoaded = true;
                SetFilter(_filter);
            }
            catch (OperationCanceledException) { }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                statusText.text = "카드 정보를 불러오지 못했습니다. 창을 다시 열어 주세요.";
                _cards.Clear();
                foreach (var item in _items) Destroy(item.gameObject);
                _items.Clear();
            }
            finally { _isLoading = false; }
        }

        private void SetFilter(int filter)
        {
            _filter = filter;
            if (!_isLoaded) return;
            int visible = 0;
            CardData first = null;
            bool selectionVisible = false;
            foreach (CardEncyclopediaItem item in _items)
            {
                bool show = filter < 0 || (int)item.Card.cardType == filter;
                item.gameObject.SetActive(show);
                if (!show) continue;
                visible++;
                first ??= item.Card;
                selectionVisible |= item.Card == _selectedCard;
            }
            for (int i = 0; i < filterButtons.Length; i++)
            {
                int type = i - 1;
                int count = type < 0 ? _cards.Count : _cards.FindAll(card => (int)card.cardType == type).Count;
                filterButtons[i].GetComponentInChildren<TMP_Text>().text = $"{(type < 0 ? "전체" : TypeName((CardType)type))} ({count})";
                filterButtons[i].interactable = type != filter;
            }
            statusText.text = $"전체 {_cards.Count}종 · 표시 {visible}종";
            cardScroll.verticalNormalizedPosition = 1f;
            if (!selectionVisible) ShowDetail(first);
        }

        private void ShowDetail(CardData card)
        {
            _selectedCard = card;
            foreach (var item in _items) item.SetSelected(item.Card == card);
            detailImage.sprite = card?.cardImage;
            detailImage.enabled = card?.cardImage != null;
            detailName.text = card?.cardName ?? "등록된 카드가 없습니다.";
            detailType.text = card == null ? "" : TypeName(card.cardType);
            detailDescription.text = card == null ? "" : string.IsNullOrWhiteSpace(card.cardDetailedDescription)
                ? card.cardDescription : $"{card.cardDescription}\n\n{card.cardDetailedDescription}";
            // 이미지가 없는 기존 카드도 상세 설명 위에 빈 공간을 남기지 않습니다.
            var body = (RectTransform)detailScroll.transform;
            body.anchoredPosition = new Vector2(body.anchoredPosition.x, detailImage.enabled ? -185 : -70);
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, detailImage.enabled ? 300 : 520);
            detailScroll.verticalNormalizedPosition = 1f;
        }

        private static string TypeName(CardType type) => type switch
        {
            CardType.Normal => "일반", CardType.Trap => "함정",
            CardType.Counter => "카운터", CardType.Wild => "와일드", _ => type.ToString(),
        };

        private void OnDestroy()
        {
            closeButton.onClick.RemoveListener(Close);
        }
    }
}
