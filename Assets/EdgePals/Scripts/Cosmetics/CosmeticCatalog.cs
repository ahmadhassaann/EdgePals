using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Cosmetics
{
    /// <summary>Every wardrobe item, in display order.</summary>
    [CreateAssetMenu(menuName = "EdgePals/Cosmetics/Cosmetic Catalog", fileName = "CosmeticCatalog")]
    public sealed class CosmeticCatalog : ScriptableObject
    {
        [Tooltip("All wardrobe items, shown in this order within each tab.")]
        [SerializeField]
        private List<CosmeticItemDefinition> items = new List<CosmeticItemDefinition>();

        [Tooltip("Material for trail ribbons (vertex-coloured, unlit).")]
        [SerializeField]
        private Material trailMaterial;

        public IReadOnlyList<CosmeticItemDefinition> Items => items;

        public Material TrailMaterial => trailMaterial;

        public CosmeticItemDefinition Find(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return null;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].ItemId == itemId)
                {
                    return items[i];
                }
            }

            return null;
        }

        /// <summary>Fills <paramref name="result"/> with the items of one slot, in catalog order.</summary>
        public void ItemsFor(CosmeticSlot slot, List<CosmeticItemDefinition> result)
        {
            result.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].Slot == slot)
                {
                    result.Add(items[i]);
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSet(List<CosmeticItemDefinition> all, Material trail)
        {
            items = all;
            trailMaterial = trail;
        }
#endif
    }
}
