using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// The menu icons (P10), from the generated menu sprite sheet. Shapes, coins, stars, medals,
    /// pet heads and world icons come from the <see cref="HudTheme"/>, which the menus share.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/UI/Menu Theme", fileName = "MenuTheme")]
    public sealed class MenuTheme : ScriptableObject
    {
        [Tooltip("The HUD theme: font, shapes, coins, stars, medals, play/pause/gear/home/back.")]
        public HudTheme hud;

        [Header("Main menu")]
        public Sprite trophy;
        public Sprite infinity;
        public Sprite friends;
        public Sprite hanger;
        public Sprite sticker;

        [Header("Common")]
        public Sprite lockIcon;
        public Sprite check;
        public Sprite cross;
        public Sprite question;
        public Sprite info;
        public Sprite parent;

        [Header("Settings")]
        public Sprite vibration;
        public Sprite globe;
        public Sprite hand;

        [Tooltip("P12: daily gift box and golden paw (album stickers).")]
        public Sprite gift;
        public Sprite goldenPaw;

        [Header("Race setup and pets")]
        [Tooltip("Easy, Normal, Hard: one, two, three paws.")]
        public Sprite[] difficulty = new Sprite[3];

        [Tooltip("Speed, Agility, Jump stat icons.")]
        public Sprite[] stats = new Sprite[3];

        [Header("How to play")]
        [Tooltip("Swipe left/right, swipe up, swipe down, double tap.")]
        public Sprite[] gestures = new Sprite[4];

        [Header("Wardrobe")]
        [Tooltip("One tab icon per CosmeticSlot, in slot order.")]
        public Sprite[] wardrobeTabs = new Sprite[6];
    }
}
