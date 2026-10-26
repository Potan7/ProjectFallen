using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;

namespace Runtime.Shared
{
    public sealed class GameOptionsService : IStartable
    {
        public const string PreferencePrefix = "ProjectFallen.Options.";
        private readonly List<Vector2Int> _resolutions = new();
        public IReadOnlyList<Vector2Int> Resolutions => _resolutions;
        public float Volume { get; private set; }
        public Vector2Int Resolution { get; private set; }
        public FullScreenMode DisplayMode { get; private set; }
        public bool VSync { get; private set; }

        public GameOptionsService()
        {
            foreach (Resolution resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (!_resolutions.Contains(size)) _resolutions.Add(size);
            }
            var current = new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            if (!_resolutions.Contains(current)) _resolutions.Add(current);

            Volume = NormalizeVolume(PlayerPrefs.GetFloat(PreferencePrefix + "Volume", 1f));
            var savedResolution = new Vector2Int(
                PlayerPrefs.GetInt(PreferencePrefix + "Width", current.x),
                PlayerPrefs.GetInt(PreferencePrefix + "Height", current.y));
            // 모니터가 바뀌어 저장한 해상도를 지원하지 않으면 현재 창 크기를 유지합니다.
            Resolution = _resolutions.Contains(savedResolution) ? savedResolution : current;
            DisplayMode = NormalizeDisplayMode(PlayerPrefs.GetInt(PreferencePrefix + "DisplayMode", (int)Screen.fullScreenMode));
            VSync = PlayerPrefs.GetInt(PreferencePrefix + "VSync", QualitySettings.vSyncCount > 0 ? 1 : 0) != 0;
        }

        public void Start() => ApplyToEngine();

        public void Apply(float volume, Vector2Int resolution, FullScreenMode displayMode, bool vSync)
        {
            Volume = NormalizeVolume(volume);
            if (_resolutions.Contains(resolution)) Resolution = resolution;
            DisplayMode = NormalizeDisplayMode((int)displayMode);
            VSync = vSync;
            ApplyToEngine();
            PlayerPrefs.SetFloat(PreferencePrefix + "Volume", Volume);
            PlayerPrefs.SetInt(PreferencePrefix + "Width", Resolution.x);
            PlayerPrefs.SetInt(PreferencePrefix + "Height", Resolution.y);
            PlayerPrefs.SetInt(PreferencePrefix + "DisplayMode", (int)DisplayMode);
            PlayerPrefs.SetInt(PreferencePrefix + "VSync", VSync ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void ApplyToEngine()
        {
            AudioListener.volume = Volume;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
#if !UNITY_EDITOR
            Screen.SetResolution(Resolution.x, Resolution.y, DisplayMode);
#endif
        }

        private static float NormalizeVolume(float volume) =>
            float.IsNaN(volume) || float.IsInfinity(volume) ? 1f : Mathf.Clamp01(volume);

        private static FullScreenMode NormalizeDisplayMode(int mode) => mode switch
        {
            (int)FullScreenMode.Windowed => FullScreenMode.Windowed,
            (int)FullScreenMode.ExclusiveFullScreen => FullScreenMode.ExclusiveFullScreen,
            _ => FullScreenMode.FullScreenWindow,
        };
    }
}
