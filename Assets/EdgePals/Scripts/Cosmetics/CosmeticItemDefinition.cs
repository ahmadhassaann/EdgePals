using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Cosmetics
{
    /// <summary>Where a wardrobe item goes. The order is also the wardrobe's tab order and the save layout.</summary>
    public enum CosmeticSlot
    {
        Hat = 0,
        Glasses = 1,
        Neck = 2,
        FurColour = 3,
        Trail = 4,
        Dance = 5
    }

    /// <summary>
    /// One wardrobe item (P10): purely cosmetic - it never changes how a pet handles. Bought
    /// with Paw Coins earned in play (never real money); some also need a number of stars.
    /// What the item does depends on its slot: hats, glasses and neckwear are prefabs placed
    /// on the pet's attach points; fur colours tint the fur; trails draw a ribbon behind the
    /// pet; dances replace the victory dance.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Cosmetics/Cosmetic Item", fileName = "Cosmetic_New")]
    public sealed class CosmeticItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable id used by saves. Never rename a shipped id.")]
        [SerializeField]
        private string itemId = "item";

        [Tooltip("Localisation key for the item's name.")]
        [SerializeField]
        private string nameKey = "cosmetic.item";

        [Tooltip("Which wardrobe tab and attach point this item uses.")]
        [SerializeField]
        private CosmeticSlot slot;

        [Tooltip("Wardrobe icon.")]
        [SerializeField]
        private Sprite icon;

        [Header("Price and unlock")]
        [Tooltip("Price in Paw Coins (earned only). 0 = free.")]
        [SerializeField]
        [Min(0)]
        private int price = 50;

        [Tooltip("Stars the player must have collected before the item can be bought. 0 = no requirement.")]
        [SerializeField]
        [Min(0)]
        private int unlockStars;

        [Header("Look")]
        [Tooltip("Hat, glasses or neckwear: the model placed on the attach point.")]
        [SerializeField]
        private GameObject prefab;

        [Tooltip("Fur colour: multiplied into the fur (white = no change). Trail: the ribbon's head colour.")]
        [SerializeField]
        private Color colorA = Color.white;

        [Tooltip("Trail: the ribbon's tail colour.")]
        [SerializeField]
        private Color colorB = Color.white;

        [Tooltip("Trail: rainbow ribbon (ignores the colours).")]
        [SerializeField]
        private bool rainbow;

        [Tooltip("Dance: the victory dance this item teaches.")]
        [SerializeField]
        private PetDance dance;

        public string ItemId => itemId;
        public string NameKey => nameKey;
        public CosmeticSlot Slot => slot;
        public Sprite Icon => icon;
        public int Price => price;
        public int UnlockStars => unlockStars;
        public GameObject Prefab => prefab;
        public Color ColorA => colorA;
        public Color ColorB => colorB;
        public bool Rainbow => rainbow;
        public PetDance Dance => dance;

#if UNITY_EDITOR
        public void EditorSetup(string id, CosmeticSlot kind, int coins, int stars, Sprite sprite, GameObject model,
            Color a, Color b, bool isRainbow, PetDance victoryDance)
        {
            itemId = id;
            nameKey = "cosmetic." + id;
            slot = kind;
            price = coins;
            unlockStars = stars;
            icon = sprite;
            prefab = model;
            colorA = a;
            colorB = b;
            rainbow = isRainbow;
            dance = victoryDance;
        }
#endif
    }
}
