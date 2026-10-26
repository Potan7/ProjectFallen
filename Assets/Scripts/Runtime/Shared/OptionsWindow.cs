using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace Runtime.Shared
{
    public sealed class OptionsWindow : MonoBehaviour
    {
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeText;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown displayModeDropdown;
        [SerializeField] private Toggle vSyncToggle;
        [SerializeField] private Button applyButton;
        [SerializeField] private Button cancelButton;
        private GameOptionsService _options;
        public bool HandleEscape { get; set; } = true;
        public bool IsOpen => gameObject.activeSelf;

        [Inject]
        public void Initialize(GameOptionsService options) => _options = options;

        private void Awake()
        {
            volumeSlider.onValueChanged.AddListener(PreviewVolume);
            applyButton.onClick.AddListener(Apply);
            cancelButton.onClick.AddListener(Close);
        }

        private void OnEnable()
        {
            // 비활성 프리팹의 캔버스는 부모가 정해진 뒤 정렬 우선순위를 활성화합니다.
            GetComponent<Canvas>().overrideSorting = true;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            var labels = new List<string>();
            int selectedResolution = 0;
            for (int i = 0; i < _options.Resolutions.Count; i++)
            {
                Vector2Int size = _options.Resolutions[i];
                labels.Add($"{size.x} × {size.y}");
                if (size == _options.Resolution) selectedResolution = i;
            }
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(labels);
            resolutionDropdown.SetValueWithoutNotify(selectedResolution);
            displayModeDropdown.ClearOptions();
            displayModeDropdown.AddOptions(new List<string> { "창 모드", "전체 창 모드", "전체 화면" });
            displayModeDropdown.SetValueWithoutNotify(_options.DisplayMode switch
            {
                FullScreenMode.Windowed => 0,
                FullScreenMode.ExclusiveFullScreen => 2,
                _ => 1,
            });
            volumeSlider.SetValueWithoutNotify(_options.Volume * 100f);
            volumeText.text = $"{Mathf.RoundToInt(_options.Volume * 100f)}%";
            vSyncToggle.SetIsOnWithoutNotify(_options.VSync);
            volumeSlider.Select();
        }

        private void Update()
        {
            if (HandleEscape && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!TryCloseDropdown()) Close();
            }
        }

        public bool TryCloseDropdown()
        {
            if (resolutionDropdown.IsExpanded) { resolutionDropdown.Hide(); return true; }
            if (displayModeDropdown.IsExpanded) { displayModeDropdown.Hide(); return true; }
            return false;
        }

        private void PreviewVolume(float percent)
        {
            AudioListener.volume = Mathf.Clamp01(percent / 100f);
            volumeText.text = $"{Mathf.RoundToInt(percent)}%";
        }

        private void Apply()
        {
            FullScreenMode mode = displayModeDropdown.value switch
            {
                0 => FullScreenMode.Windowed,
                2 => FullScreenMode.ExclusiveFullScreen,
                _ => FullScreenMode.FullScreenWindow,
            };
            _options.Apply(volumeSlider.value / 100f, _options.Resolutions[resolutionDropdown.value], mode, vSyncToggle.isOn);
            Close();
        }

        public void Close()
        {
            resolutionDropdown.Hide();
            displayModeDropdown.Hide();
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            // 저장하지 않고 닫거나 씬을 나가면 음량 미리 듣기도 되돌립니다.
            if (_options != null) AudioListener.volume = _options.Volume;
        }

        private void OnDestroy()
        {
            volumeSlider.onValueChanged.RemoveListener(PreviewVolume);
            applyButton.onClick.RemoveListener(Apply);
            cancelButton.onClick.RemoveListener(Close);
        }
    }
}
