using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Utilities;

namespace EdgePals.UI
{
    /// <summary>
    /// Localization (P09 minimal, P10 full): key -> string for the current language, with the
    /// fallback language (English) behind it, so a key missing from a translation shows in
    /// English and a key missing everywhere shows as the key (visible, never blank).
    ///
    /// The language can change at runtime (<see cref="SetLanguage"/>); every
    /// <see cref="LocalizedText"/> on screen updates through <see cref="LanguageChanged"/>.
    /// Strings are looked up when a text is shown or the language changes, never per frame.
    /// </summary>
    public sealed class LocalizationService
    {
        /// <summary>Prefix of untranslated placeholder strings (e.g. the Urdu table until translated).</summary>
        public const string TodoPrefix = "TODO";

        private readonly Dictionary<string, string> _strings = new Dictionary<string, string>(256);
        private readonly Dictionary<string, string> _fallback = new Dictionary<string, string>(256);
        private LocalizationSet _set;

        public string LanguageCode { get; private set; } = "en";

        public bool RightToLeft { get; private set; }

        public LocalizationSet Set => _set;

        /// <summary>Raised after the language changed. Listeners re-read their strings.</summary>
        public event Action LanguageChanged;

        /// <summary>Single-table service (P09 HUD on its own).</summary>
        public LocalizationService(LocalizationTable table)
        {
            Load(table);
        }

        public LocalizationService(LocalizationSet set, string languageCode)
        {
            _set = set;
            Fill(_fallback, set != null ? set.Fallback : null);
            SetLanguage(languageCode);
        }

        /// <summary>Replaces everything with one table (it is also the fallback).</summary>
        public void Load(LocalizationTable table)
        {
            Fill(_fallback, table);
            Fill(_strings, table);
            if (table != null)
            {
                LanguageCode = table.LanguageCode;
                RightToLeft = table.RightToLeft;
            }
        }

        /// <summary>Switches language at runtime. Unknown codes fall back to the first (English) table.</summary>
        public bool SetLanguage(string languageCode)
        {
            if (_set == null)
            {
                return false;
            }

            LocalizationTable table = _set.Find(languageCode);
            if (table == null || !IsOffered(table))
            {
                table = _set.Fallback;
            }

            if (table == null)
            {
                return false;
            }

            Fill(_strings, table);
            LanguageCode = table.LanguageCode;
            RightToLeft = table.RightToLeft;
            GameLog.Info("Language: " + table.LanguageName + " (" + table.LanguageCode + ").");
            LanguageChanged?.Invoke();
            return true;
        }

        /// <summary>The next language in the set (for a one-button language switch).</summary>
        public string NextLanguage()
        {
            if (_set == null || _set.Tables.Count == 0)
            {
                return LanguageCode;
            }

            int count = _set.Tables.Count;
            for (int i = 0; i < count; i++)
            {
                if (_set.Tables[i] != null && _set.Tables[i].LanguageCode == LanguageCode)
                {
                    // P17: skip languages that are not offered in this build (untranslated placeholders).
                    for (int step = 1; step < count; step++)
                    {
                        LocalizationTable next = _set.Tables[(i + step) % count];
                        if (next != null && IsOffered(next))
                        {
                            return next.LanguageCode;
                        }
                    }

                    return LanguageCode;
                }
            }

            return _set.Tables[0].LanguageCode;
        }

        /// <summary>How many languages a player can pick in this build (the Language button hides at 1).</summary>
        public int OfferedLanguageCount
        {
            get
            {
                int offered = 0;
                if (_set != null)
                {
                    for (int i = 0; i < _set.Tables.Count; i++)
                    {
                        if (_set.Tables[i] != null && IsOffered(_set.Tables[i]))
                        {
                            offered++;
                        }
                    }
                }

                return offered;
            }
        }

        /// <summary>
        /// P17: release builds offer only finished languages; the Editor and development builds offer
        /// every table, so untranslated lines can be checked in place.
        /// </summary>
        public static bool IsOffered(LocalizationTable table)
        {
            return table != null && (UnityEngine.Debug.isDebugBuild || !table.HasPlaceholders);
        }

        public string LanguageName(string languageCode)
        {
            LocalizationTable table = _set != null ? _set.Find(languageCode) : null;
            return table != null ? table.LanguageName : languageCode;
        }

        public string Get(string key)
        {
            if (key == null)
            {
                return string.Empty;
            }

            if (_strings.TryGetValue(key, out string text))
            {
                return text;
            }

            return _fallback.TryGetValue(key, out text) ? text : key;
        }

        public bool Has(string key)
        {
            return key != null && (_strings.ContainsKey(key) || _fallback.ContainsKey(key));
        }

        /// <summary>
        /// Right-to-left layout for this text: only for an RTL language and only for real
        /// translations (an untranslated "TODO" placeholder is Latin script and reads left to right).
        /// </summary>
        public bool IsRightToLeft(string text)
        {
            return RightToLeft && text != null && !text.StartsWith(TodoPrefix, StringComparison.Ordinal);
        }

        private static void Fill(Dictionary<string, string> target, LocalizationTable table)
        {
            target.Clear();
            if (table == null)
            {
                return;
            }

            IReadOnlyList<LocalizedEntry> entries = table.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!string.IsNullOrEmpty(entries[i].key))
                {
                    target[entries[i].key] = entries[i].text ?? string.Empty;
                }
            }
        }

        /// <summary>The registered service, or one made from <paramref name="fallback"/> (a race scene played on its own).</summary>
        public static LocalizationService Ensure(LocalizationTable fallback)
        {
            if (ServiceLocator.TryGet(out LocalizationService service))
            {
                return service;
            }

            service = new LocalizationService(fallback);
            ServiceLocator.Register(service);
            return service;
        }

        /// <summary>
        /// The registered service, or one made from <paramref name="set"/> in the saved language.
        /// A single-table service registered earlier (a race played on its own) is upgraded.
        /// </summary>
        public static LocalizationService Ensure(LocalizationSet set)
        {
            if (ServiceLocator.TryGet(out LocalizationService service))
            {
                if (service._set == null && set != null)
                {
                    service._set = set;
                    Fill(service._fallback, set.Fallback);
                    service.SetLanguage(SavedLanguage());
                }

                return service;
            }

            service = new LocalizationService(set, SavedLanguage());
            ServiceLocator.Register(service);
            return service;
        }

        private static string SavedLanguage()
        {
            return ServiceLocator.TryGet(out ISettingsService settings) ? settings.LanguageCode : "en";
        }
    }
}
