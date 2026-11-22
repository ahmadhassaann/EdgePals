using EdgePals.Core;
using TMPro;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Puts a localized string into the TextMeshPro text on this object, and updates it when
    /// the language changes at runtime. For static labels (buttons, titles); texts with numbers
    /// or names are set by their screen instead.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class LocalizedText : MonoBehaviour
    {
        [Tooltip("String table key, e.g. 'menu.play'.")]
        [SerializeField]
        private string key = string.Empty;

        private TMP_Text _text;
        private LocalizationService _service;

        public string Key
        {
            get => key;
            set
            {
                key = value;
                Refresh();
            }
        }

        public void EditorSetup(string textKey)
        {
            key = textKey;
        }

        private void OnEnable()
        {
            _text = GetComponent<TMP_Text>();
            if (_service == null && ServiceLocator.TryGet(out _service))
            {
                _service.LanguageChanged += Refresh;
            }

            Refresh();
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                _service.LanguageChanged -= Refresh;
            }
        }

        public void Refresh()
        {
            if (_text == null || string.IsNullOrEmpty(key))
            {
                return;
            }

            if (_service == null && ServiceLocator.TryGet(out _service))
            {
                _service.LanguageChanged += Refresh;
            }

            if (_service == null)
            {
                return;
            }

            string value = _service.Get(key);
            _text.isRightToLeftText = _service.IsRightToLeft(value);
            _text.text = value;
        }
    }
}
