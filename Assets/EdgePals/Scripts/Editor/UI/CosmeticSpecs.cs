using EdgePals.Cosmetics;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>One wardrobe item's design: drives its model, its icon and its asset.</summary>
    internal sealed class CosmeticSpec
    {
        public string Id;
        public string Name;
        public CosmeticSlot Slot;
        public int Price;
        public int Stars;
        public Color A = Color.white;
        public Color B = Color.white;
        public bool Rainbow;
        public PetDance Dance;

        /// <summary>Shape variant within the slot (hat: 0 party, 1 beanie, 2 flowers, 3 top hat, 4 crown...).</summary>
        public int Shape;
    }

    /// <summary>
    /// The wardrobe (P10): 29 items over six tabs. Prices are in Paw Coins earned in races
    /// (about 100-150 per race), so a first item is one race away and the best ones take a
    /// cup or two. A few need stars too, so they feel earned rather than bought.
    /// </summary>
    internal static class CosmeticSpecs
    {
        private static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly CosmeticSpec[] All =
        {
            // Hats
            new CosmeticSpec { Id = "hat_party", Name = "Party Hat", Slot = CosmeticSlot.Hat, Price = 40, A = C(1f, 0.45f, 0.45f), B = C(1f, 0.85f, 0.3f), Shape = 0 },
            new CosmeticSpec { Id = "hat_beanie", Name = "Cosy Beanie", Slot = CosmeticSlot.Hat, Price = 60, A = C(0.6f, 0.5f, 0.95f), B = C(1f, 1f, 1f), Shape = 1 },
            new CosmeticSpec { Id = "hat_flowers", Name = "Flower Crown", Slot = CosmeticSlot.Hat, Price = 80, A = C(1f, 0.6f, 0.75f), B = C(0.45f, 0.8f, 0.45f), Shape = 2 },
            new CosmeticSpec { Id = "hat_tophat", Name = "Top Hat", Slot = CosmeticSlot.Hat, Price = 120, Stars = 5, A = C(0.25f, 0.22f, 0.3f), B = C(1f, 0.45f, 0.45f), Shape = 3 },
            new CosmeticSpec { Id = "hat_crown", Name = "Golden Crown", Slot = CosmeticSlot.Hat, Price = 200, Stars = 20, A = C(1f, 0.8f, 0.2f), B = C(0.45f, 0.75f, 1f), Shape = 4 },

            // Glasses
            new CosmeticSpec { Id = "glasses_round", Name = "Round Specs", Slot = CosmeticSlot.Glasses, Price = 40, A = C(0.35f, 0.25f, 0.2f), B = C(0.75f, 0.9f, 1f), Shape = 0 },
            new CosmeticSpec { Id = "glasses_star", Name = "Star Shades", Slot = CosmeticSlot.Glasses, Price = 70, A = C(1f, 0.8f, 0.2f), B = C(1f, 0.6f, 0.75f), Shape = 1 },
            new CosmeticSpec { Id = "glasses_heart", Name = "Heart Shades", Slot = CosmeticSlot.Glasses, Price = 90, A = C(1f, 0.4f, 0.5f), B = C(1f, 0.75f, 0.8f), Shape = 2 },
            new CosmeticSpec { Id = "glasses_cool", Name = "Cool Shades", Slot = CosmeticSlot.Glasses, Price = 110, Stars = 8, A = C(0.2f, 0.2f, 0.25f), B = C(0.25f, 0.3f, 0.45f), Shape = 3 },

            // Scarves and collars
            new CosmeticSpec { Id = "neck_scarf", Name = "Snug Scarf", Slot = CosmeticSlot.Neck, Price = 40, A = C(1f, 0.45f, 0.45f), B = C(1f, 0.85f, 0.85f), Shape = 0 },
            new CosmeticSpec { Id = "neck_bowtie", Name = "Bow Tie", Slot = CosmeticSlot.Neck, Price = 50, A = C(0.45f, 0.6f, 1f), B = C(0.3f, 0.4f, 0.8f), Shape = 1 },
            new CosmeticSpec { Id = "neck_bandana", Name = "Bandana", Slot = CosmeticSlot.Neck, Price = 70, A = C(0.45f, 0.82f, 0.62f), B = C(1f, 1f, 1f), Shape = 2 },
            new CosmeticSpec { Id = "neck_bell", Name = "Bell Collar", Slot = CosmeticSlot.Neck, Price = 90, A = C(0.7f, 0.55f, 0.95f), B = C(1f, 0.8f, 0.2f), Shape = 3 },

            // Fur colours (multiplied into the fur: soft, never neon)
            new CosmeticSpec { Id = "fur_strawberry", Name = "Strawberry", Slot = CosmeticSlot.FurColour, Price = 60, A = C(1f, 0.78f, 0.82f) },
            new CosmeticSpec { Id = "fur_mint", Name = "Mint", Slot = CosmeticSlot.FurColour, Price = 60, A = C(0.78f, 1f, 0.88f) },
            new CosmeticSpec { Id = "fur_lavender", Name = "Lavender", Slot = CosmeticSlot.FurColour, Price = 80, A = C(0.85f, 0.8f, 1f) },
            new CosmeticSpec { Id = "fur_sunshine", Name = "Sunshine", Slot = CosmeticSlot.FurColour, Price = 100, A = C(1f, 0.93f, 0.62f) },
            new CosmeticSpec { Id = "fur_sky", Name = "Sky Blue", Slot = CosmeticSlot.FurColour, Price = 100, Stars = 10, A = C(0.75f, 0.88f, 1f) },

            // Trails
            new CosmeticSpec { Id = "trail_gold", Name = "Gold Sparkle", Slot = CosmeticSlot.Trail, Price = 80, A = C(1f, 0.85f, 0.3f), B = C(1f, 1f, 0.8f) },
            new CosmeticSpec { Id = "trail_bubblegum", Name = "Bubblegum", Slot = CosmeticSlot.Trail, Price = 80, A = C(1f, 0.55f, 0.75f), B = C(0.8f, 0.6f, 1f) },
            new CosmeticSpec { Id = "trail_ocean", Name = "Ocean", Slot = CosmeticSlot.Trail, Price = 80, A = C(0.35f, 0.75f, 1f), B = C(0.5f, 1f, 0.85f) },
            new CosmeticSpec { Id = "trail_rainbow", Name = "Rainbow", Slot = CosmeticSlot.Trail, Price = 150, Stars = 15, Rainbow = true },

            // Victory dances
            new CosmeticSpec { Id = "dance_spin", Name = "Spin", Slot = CosmeticSlot.Dance, Price = 40, Dance = PetDance.Spin },
            new CosmeticSpec { Id = "dance_swirl", Name = "Tail Swirl", Slot = CosmeticSlot.Dance, Price = 40, Dance = PetDance.TailSwirl },
            new CosmeticSpec { Id = "dance_hops", Name = "Bunny Hops", Slot = CosmeticSlot.Dance, Price = 40, Dance = PetDance.BunnyHops },
            new CosmeticSpec { Id = "dance_wiggle", Name = "Wiggle", Slot = CosmeticSlot.Dance, Price = 40, Dance = PetDance.Wiggle },
            new CosmeticSpec { Id = "dance_jump", Name = "Happy Jump", Slot = CosmeticSlot.Dance, Price = 90, Dance = PetDance.HappyJump },
            new CosmeticSpec { Id = "dance_shimmy", Name = "Shimmy", Slot = CosmeticSlot.Dance, Price = 90, Stars = 5, Dance = PetDance.Shimmy }
        };
    }
}
