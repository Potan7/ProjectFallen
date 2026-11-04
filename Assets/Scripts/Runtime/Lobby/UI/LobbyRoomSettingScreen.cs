using System;
using System.Collections.Generic;
using Runtime.Game.Card;
using Runtime.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Runtime.Lobby.UI
{
    public sealed class LobbyRoomSettingScreen : MonoBehaviour
    {
        [SerializeField] private GameObject window;
        [SerializeField] private GameObject rulesPanel;
        [SerializeField] private GameObject cardsPanel;
        [SerializeField] private Button rulesTab;
        [SerializeField] private Button cardsTab;
        // 응답 시간(5초 단위), 선택지, 턴 드로우, 맵 길이(4칸 단위), 와일드 타일.
        [SerializeField] private Slider[] ruleSliders;
        [SerializeField] private TMP_Text[] ruleValueTexts;
        [SerializeField] private Toggle useDraftToggle;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text catalogStatusText;
        [SerializeField] private TMP_Text selectedPackText;
        [SerializeField] private TMP_InputField cardSearch;
        [SerializeField] private Button[] categoryButtons;
        [SerializeField] private Button allowAllButton;
        [SerializeField] private Button excludeAllButton;
        [SerializeField] private ScrollRect packScroll;
        [SerializeField] private ScrollRect cardScroll;
        [SerializeField] private LobbyCardSettingRow rowPrefab;
        [SerializeField] private Button applyButton;
        [SerializeField] private Button defaultsButton;
        [SerializeField] private Button closeButton;
        private readonly List<LobbyCardSettingRow> _packRows = new();
        private readonly List<LobbyCardSettingRow> _cardRows = new();
        private readonly HashSet<string> _disabledPacks = new(StringComparer.Ordinal);
        private readonly HashSet<string> _disabledCards = new(StringComparer.Ordinal);
        private LobbyNetworkManager _networkManager;
        private string _selectedPack;
        private int _category = -1;
        private bool _catalogBuilt;
        private bool _editable;
        private CardCatalogService Catalog => _networkManager.CardCatalog;

        public void Initialize(LobbyNetworkManager networkManager)
        {
            _networkManager = networkManager;
            _networkManager.RoomSettingsChanged += OnSettingsChanged;
        }

        private void Awake()
        {
            foreach (var slider in ruleSliders) slider.onValueChanged.AddListener(OnValueChanged);
            useDraftToggle.onValueChanged.AddListener(OnDraftChanged);
            applyButton.onClick.AddListener(Apply);
            defaultsButton.onClick.AddListener(ResetDefaults);
            closeButton.onClick.AddListener(Close);
            rulesTab.onClick.AddListener(ShowRules);
            cardsTab.onClick.AddListener(ShowCards);
            cardSearch.onValueChanged.AddListener(OnSearchChanged);
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                int category = i - 1;
                categoryButtons[i].onClick.AddListener(() => { _category = category; FilterCards(); });
            }
            allowAllButton.onClick.AddListener(AllowAll);
            excludeAllButton.onClick.AddListener(ExcludeAll);
            window.SetActive(false);
        }

        public void Open()
        {
            window.SetActive(true);
            window.transform.SetAsLastSibling();
            Refresh();
            ShowRules();
        }

        public void Close() => window.SetActive(false);
        private void ShowRules()
        {
            rulesPanel.SetActive(true); cardsPanel.SetActive(false);
            rulesTab.image.color = new Color(.14f, .37f, .48f);
            cardsTab.image.color = new Color(.14f, .2f, .28f);
        }
        private void ShowCards()
        {
            rulesPanel.SetActive(false); cardsPanel.SetActive(true);
            rulesTab.image.color = new Color(.14f, .2f, .28f);
            cardsTab.image.color = new Color(.14f, .37f, .48f);
            TryBuildCatalog();
        }

        private void Refresh()
        {
            _editable = _networkManager.CanEditRoomSettings;
            SetValues(_networkManager.CurrentRoomSettings);
            foreach (var slider in ruleSliders) slider.interactable = _editable;
            useDraftToggle.interactable = _editable;
            applyButton.gameObject.SetActive(_editable);
            defaultsButton.gameObject.SetActive(_editable);
            statusText.text = _editable ? "적용하면 전원의 준비가 해제됩니다. 닫으면 변경사항이 취소됩니다." : "방장이 설정한 규칙입니다. 참가자는 조회만 가능합니다.";
            TryBuildCatalog();
            RefreshRows();
            OnValueChanged(0);
        }

        private void SetValues(RoomSettings settings)
        {
            int[] values = { settings.CardResponseSeconds / 5, settings.TurnDraftCandidateCount, settings.TurnDrawCount, settings.MapLength / 4, settings.WildTileCount };
            for (int i = 0; i < values.Length; i++) ruleSliders[i].SetValueWithoutNotify(values[i]);
            useDraftToggle.SetIsOnWithoutNotify(settings.UseTurnDraft);
            _disabledPacks.Clear();
            _disabledCards.Clear();
            _disabledPacks.UnionWith(settings.DisabledPacks ?? Array.Empty<string>());
            _disabledCards.UnionWith(settings.DisabledCards ?? Array.Empty<string>());
            OnValueChanged(0);
        }

        private RoomSettings ReadValues() => new()
        {
            CardResponseSeconds = Mathf.RoundToInt(ruleSliders[0].value) * 5,
            TurnDraftCandidateCount = Mathf.RoundToInt(ruleSliders[1].value),
            TurnDrawCount = Mathf.RoundToInt(ruleSliders[2].value),
            MapLength = Mathf.RoundToInt(ruleSliders[3].value) * 4,
            WildTileCount = Mathf.RoundToInt(ruleSliders[4].value),
            UseTurnDraft = useDraftToggle.isOn,
            DisabledPacks = Sorted(_disabledPacks), DisabledCards = Sorted(_disabledCards)
        };

        private static string[] Sorted(HashSet<string> source)
        {
            var values = new string[source.Count];
            source.CopyTo(values);
            Array.Sort(values, StringComparer.Ordinal);
            return values;
        }

        private void OnValueChanged(float value)
        {
            ruleValueTexts[0].text = $"{Mathf.RoundToInt(ruleSliders[0].value) * 5}초";
            ruleValueTexts[1].text = $"최대 {Mathf.RoundToInt(ruleSliders[1].value)}장 중 1장";
            ruleValueTexts[2].text = $"턴마다 {Mathf.RoundToInt(ruleSliders[2].value)}장";
            ruleValueTexts[3].text = $"{Mathf.RoundToInt(ruleSliders[3].value) * 4}칸";
            ruleValueTexts[4].text = $"{Mathf.RoundToInt(ruleSliders[4].value)}개";
            ruleSliders[1].interactable = _editable && useDraftToggle.isOn && ruleSliders[2].value > 0;
        }
        private void OnDraftChanged(bool value) => OnValueChanged(0);
        private void OnSearchChanged(string value) => FilterCards();

        private void TryBuildCatalog()
        {
            if (_catalogBuilt || Catalog == null || !Catalog.IsReady) return;
            if (!Catalog.IsValid) { catalogStatusText.text = "카드팩을 불러오지 못했습니다."; return; }
            foreach (var pack in Catalog.Packs)
            {
                string name = pack.DataPackName;
                var row = Instantiate(rowPrefab, packScroll.content);
                int count = 0;
                foreach (var card in Catalog.Cards) if (RoomSettings.PackOf(card.namespaceId) == name) count++;
                row.Bind(name, name, $"v{pack.Version} · {count}종", enabled =>
                {
                    if (!_editable) return;
                    if (enabled) _disabledPacks.Remove(name); else _disabledPacks.Add(name);
                    RefreshRows();
                }, () => SelectPack(name));
                _packRows.Add(row);
                _selectedPack ??= name;
            }
            foreach (var card in Catalog.Cards)
            {
                string id = card.namespaceId;
                var row = Instantiate(rowPrefab, cardScroll.content);
                row.Bind(id, card.cardName, $"[{TypeName(card.cardType)}] {card.cardDescription}", enabled =>
                {
                    if (!_editable) return;
                    if (enabled) _disabledCards.Remove(id); else _disabledCards.Add(id);
                    RefreshRows();
                });
                _cardRows.Add(row);
            }
            _catalogBuilt = true;
            RefreshRows();
        }

        private static string TypeName(CardType type) => type switch
        { CardType.Normal => "일반", CardType.Trap => "함정", CardType.Counter => "카운터", _ => "와일드" };

        private void SelectPack(string pack) { _selectedPack = pack; RefreshRows(); cardScroll.verticalNormalizedPosition = 1; }
        private void RefreshRows()
        {
            foreach (var row in _packRows) row.Refresh(!_disabledPacks.Contains(row.Key), _editable);
            int enabled = 0;
            foreach (var row in _cardRows)
            {
                bool packEnabled = !_disabledPacks.Contains(RoomSettings.PackOf(row.Key));
                bool allowed = !_disabledCards.Contains(row.Key);
                row.Refresh(packEnabled && allowed, _editable && packEnabled);
                if (packEnabled && allowed) enabled++;
            }
            if (_catalogBuilt) catalogStatusText.text = $"설치된 카드팩 {_packRows.Count}개 · 허용 {enabled}/{_cardRows.Count}종";
            allowAllButton.interactable = excludeAllButton.interactable = _editable && _selectedPack != null && !_disabledPacks.Contains(_selectedPack);
            FilterCards();
        }

        private void FilterCards()
        {
            selectedPackText.text = _selectedPack == null ? "카드팩을 선택하세요" : $"{_selectedPack} · 카드별 허용 설정";
            string query = cardSearch.text.Trim();
            for (int i = 0; i < _cardRows.Count; i++)
            {
                var card = Catalog.Cards[i];
                bool show = RoomSettings.PackOf(card.namespaceId) == _selectedPack && (_category < 0 || (int)card.cardType == _category) &&
                    (query.Length == 0 || card.cardName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || card.namespaceId.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || (card.cardDescription ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                _cardRows[i].gameObject.SetActive(show);
            }
            for (int i = 0; i < categoryButtons.Length; i++) categoryButtons[i].interactable = i - 1 != _category;
        }

        private void AllowAll() => SetPackCards(true);
        private void ExcludeAll() => SetPackCards(false);
        private void SetPackCards(bool enabled)
        {
            if (!_editable || _selectedPack == null || _disabledPacks.Contains(_selectedPack)) return;
            foreach (var row in _cardRows)
                if (RoomSettings.PackOf(row.Key) == _selectedPack)
                { if (enabled) _disabledCards.Remove(row.Key); else _disabledCards.Add(row.Key); }
            RefreshRows();
        }

        private void ResetDefaults() { if (!_editable) return; SetValues(RoomSettings.Default); RefreshRows(); }
        private void Apply()
        {
            if (!_editable) return;
            if (!_networkManager.ApplyRoomSettings(ReadValues()))
            { statusText.text = _networkManager.RoomSettingsError ?? "로비에서 방장만 변경할 수 있습니다."; return; }
            Close();
        }
        private void OnSettingsChanged() { if (window.activeSelf) Refresh(); }
        private void Update()
        {
            if (!window.activeSelf) return;
            if (!_catalogBuilt) TryBuildCatalog();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }
        private void OnDestroy()
        {
            if (_networkManager != null) _networkManager.RoomSettingsChanged -= OnSettingsChanged;
        }
    }
}
