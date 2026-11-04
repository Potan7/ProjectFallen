using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Runtime.Lobby.UI
{
    public sealed class LobbyCardSettingRow : MonoBehaviour
    {
        [SerializeField] private Toggle enabledToggle;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Button detailsButton;
        private Action<bool> _changed;
        private Action _details;
        public string Key { get; private set; }

        private void Awake()
        {
            enabledToggle.onValueChanged.AddListener(OnChanged);
            detailsButton.onClick.AddListener(OnDetails);
        }

        public void Bind(string key, string title, string description, Action<bool> changed, Action details = null)
        {
            Key = key;
            titleText.text = title;
            descriptionText.text = description;
            _changed = changed;
            _details = details;
            detailsButton.gameObject.SetActive(details != null);
        }

        public void Refresh(bool enabled, bool editable)
        {
            enabledToggle.SetIsOnWithoutNotify(enabled);
            enabledToggle.interactable = editable;
            titleText.color = enabled ? Color.white : new Color(.5f, .55f, .62f);
        }

        private void OnChanged(bool value) => _changed?.Invoke(value);
        private void OnDetails() => _details?.Invoke();
    }
}
