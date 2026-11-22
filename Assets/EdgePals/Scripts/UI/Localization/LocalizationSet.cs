using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Every language the game ships (P10). The first table is the fallback language
    /// (English): any key missing from another language shows in English, never blank.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/UI/Localization Set", fileName = "Localization")]
    public sealed class LocalizationSet : ScriptableObject
    {
        [Tooltip("One table per language. The first one is the fallback (English).")]
        [SerializeField]
        private List<LocalizationTable> tables = new List<LocalizationTable>();

        public IReadOnlyList<LocalizationTable> Tables => tables;

        public LocalizationTable Fallback => tables.Count > 0 ? tables[0] : null;

        public LocalizationTable Find(string languageCode)
        {
            for (int i = 0; i < tables.Count; i++)
            {
                if (tables[i] != null && tables[i].LanguageCode == languageCode)
                {
                    return tables[i];
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<LocalizationTable> all)
        {
            tables = all;
        }
#endif
    }
}
