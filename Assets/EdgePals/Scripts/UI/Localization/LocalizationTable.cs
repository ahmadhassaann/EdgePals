using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>One localized string: a stable key and its text in this table's language.</summary>
    [Serializable]
    public struct LocalizedEntry
    {
        [Tooltip("Stable key, e.g. 'hud.go'. Never rename once shipped.")]
        public string key;

        [Tooltip("The text. Number slots use TextMeshPro SetText syntax ({0}, {1}); names use {name}.")]
        [TextArea(1, 3)]
        public string text;
    }

    /// <summary>
    /// The strings of one language (English first; Urdu and others later). A minimal table until
    /// the full localization of P10: key -> string, looked up once and cached by
    /// <see cref="LocalizationService"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/UI/Localization Table", fileName = "Strings_en")]
    public sealed class LocalizationTable : ScriptableObject
    {
        [Tooltip("Language code, e.g. 'en'.")]
        [SerializeField]
        private string languageCode = "en";

        [Tooltip("The language's own name, shown in Settings (e.g. 'English', 'Urdu').")]
        [SerializeField]
        private string languageName = "English";

        [Tooltip("Right-to-left script (Urdu, Arabic). Texts are laid out right to left once real translations exist.")]
        [SerializeField]
        private bool rightToLeft;

        [Tooltip("Every string in this language.")]
        [SerializeField]
        private List<LocalizedEntry> entries = new List<LocalizedEntry>();

        public string LanguageCode => languageCode;
        public string LanguageName => languageName;
        public bool RightToLeft => rightToLeft;
        public IReadOnlyList<LocalizedEntry> Entries => entries;

        /// <summary>
        /// P17: true while any line is still an untranslated placeholder ("TODO(ur): ..."). Release
        /// builds do not offer such a language; the Editor and development builds still do, so
        /// translators can see what is missing.
        /// </summary>
        public bool HasPlaceholders
        {
            get
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].text != null && entries[i].text.StartsWith("TODO(", System.StringComparison.Ordinal))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

#if UNITY_EDITOR
        public void EditorSet(string code, List<LocalizedEntry> all)
        {
            EditorSet(code, code == "en" ? "English" : code, false, all);
        }

        public void EditorSet(string code, string name, bool rtl, List<LocalizedEntry> all)
        {
            languageCode = code;
            languageName = name;
            rightToLeft = rtl;
            entries = all ?? new List<LocalizedEntry>();
        }
#endif
    }
}
