if (!UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Run in Play Mode with MainMenu or GameScene open.");
void Check(bool value, string message) { if (!value) throw new System.Exception(message); }
var window = UnityEngine.Object.FindFirstObjectByType<Runtime.Shared.OptionsWindow>(UnityEngine.FindObjectsInactive.Include);
Check(window != null, "Options window missing.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var settings = (Runtime.Shared.GameOptionsService)typeof(Runtime.Shared.OptionsWindow).GetField("_options", flags).GetValue(window);
Check(settings != null, "Options service was not injected.");
string prefix = Runtime.Shared.GameOptionsService.PreferencePrefix;
string[] keys = { "Volume", "Width", "Height", "DisplayMode", "VSync" };
var existing = new bool[keys.Length];
var values = new float[keys.Length];
for (int i = 0; i < keys.Length; i++)
{
    existing[i] = UnityEngine.PlayerPrefs.HasKey(prefix + keys[i]);
    values[i] = i == 0 ? UnityEngine.PlayerPrefs.GetFloat(prefix + keys[i]) : UnityEngine.PlayerPrefs.GetInt(prefix + keys[i]);
}
float volume = settings.Volume;
var size = settings.Resolution;
var mode = settings.DisplayMode;
bool vSync = settings.VSync;
bool wasOpen = window.IsOpen;
try
{
    window.Open();
    var data = new UnityEditor.SerializedObject(window);
    var slider = (UnityEngine.UI.Slider)data.FindProperty("volumeSlider").objectReferenceValue;
    var modes = (TMPro.TMP_Dropdown)data.FindProperty("displayModeDropdown").objectReferenceValue;
    var resolutions = (TMPro.TMP_Dropdown)data.FindProperty("resolutionDropdown").objectReferenceValue;
    var sync = (UnityEngine.UI.Toggle)data.FindProperty("vSyncToggle").objectReferenceValue;
    var apply = (UnityEngine.UI.Button)data.FindProperty("applyButton").objectReferenceValue;
    var cancel = (UnityEngine.UI.Button)data.FindProperty("cancelButton").objectReferenceValue;
    Check(resolutions.options.Count == settings.Resolutions.Count && modes.options.Count == 3, "Display choices must populate on open.");
    slider.value = 37;
    Check(UnityEngine.Mathf.Abs(UnityEngine.AudioListener.volume - 0.37f) < 0.001f, "Volume must preview immediately.");
    Check(settings.Volume == volume, "Preview must not commit the value.");
    cancel.onClick.Invoke();
    Check(!window.IsOpen && UnityEngine.Mathf.Abs(UnityEngine.AudioListener.volume - volume) < 0.001f, "Cancel must close and restore volume.");
    window.Open();
    slider.value = 23; modes.value = 0; resolutions.value = 0; sync.isOn = !vSync;
    apply.onClick.Invoke();
    Check(!window.IsOpen && UnityEngine.Mathf.Abs(settings.Volume - 0.23f) < 0.001f, "Apply must commit and close.");
    var reloaded = new Runtime.Shared.GameOptionsService();
    Check(UnityEngine.Mathf.Abs(reloaded.Volume - 0.23f) < 0.001f && reloaded.DisplayMode == UnityEngine.FullScreenMode.Windowed &&
        reloaded.Resolution == settings.Resolutions[0] && reloaded.VSync == !vSync, "All options must survive service recreation.");
    UnityEngine.PlayerPrefs.SetFloat(prefix + "Volume", float.NaN);
    UnityEngine.PlayerPrefs.SetInt(prefix + "Width", -1); UnityEngine.PlayerPrefs.SetInt(prefix + "Height", 0);
    UnityEngine.PlayerPrefs.SetInt(prefix + "DisplayMode", -99);
    var invalid = new Runtime.Shared.GameOptionsService();
    Check(invalid.Volume == 1f && invalid.Resolution.x > 0 && invalid.Resolution.y > 0 && invalid.DisplayMode == UnityEngine.FullScreenMode.FullScreenWindow,
        "Invalid saved values must fall back to usable settings.");
    return "PASS: options DI, audio preview, cancel rollback, apply persistence, service reload and invalid setting recovery.";
}
finally
{
    settings.Apply(volume, size, mode, vSync);
    for (int i = 0; i < keys.Length; i++)
    {
        if (!existing[i]) UnityEngine.PlayerPrefs.DeleteKey(prefix + keys[i]);
        else if (i == 0) UnityEngine.PlayerPrefs.SetFloat(prefix + keys[i], values[i]);
        else UnityEngine.PlayerPrefs.SetInt(prefix + keys[i], (int)values[i]);
    }
    UnityEngine.PlayerPrefs.Save();
    if (wasOpen) window.Open(); else window.Close();
}
