using EdgePals.Visuals;
using UnityEngine;

namespace EdgePals.EditorTools.ThirdParty
{
    /// <summary>What a prop is, for baking and placement.</summary>
    internal enum PropKind
    {
        Tree,
        Bush,
        Flower,
        Grass,
        Solid,
        Hero
    }

    /// <summary>One model to take from a pack, and how it should behave in the game.</summary>
    internal sealed class PropSpec
    {
        public string File;
        public string Id;
        public PropKind Kind;
        public float Height;
        public float Weight;
        public float MinDistance;
        public float MaxDistance;
        public float Clearance;

        /// <summary>False for props of another world (P06 river props): baked into prefabs, but not added to the meadow PropSet.</summary>
        public bool InMeadowSet = true;

        /// <summary>When above zero, scale to this footprint (largest of width and depth) instead of to Height. For flat props.</summary>
        public float Width;

        public bool IsFoliage => Kind == PropKind.Tree || Kind == PropKind.Bush || Kind == PropKind.Flower || Kind == PropKind.Grass;

        /// <summary>Sway weight at the top of the prop (0 = rigid).</summary>
        public float TopSway
        {
            get
            {
                switch (Kind)
                {
                    case PropKind.Tree: return 0.35f;
                    case PropKind.Bush: return 0.2f;
                    case PropKind.Flower: return 1f;
                    case PropKind.Grass: return 1f;
                    default: return 0f;
                }
            }
        }

        public PropPlacementMode Placement => Kind == PropKind.Hero ? PropPlacementMode.RuntimePooled : PropPlacementMode.BakedIntoSegment;
    }

    /// <summary>Recolours one family of a pack's colours onto the Sunny Toybox palette.</summary>
    internal struct ColorRemap
    {
        /// <summary>Hue range in degrees (wraps through 0 when Min > Max). Ignored when GreysOnly.</summary>
        public float HueMin;
        public float HueMax;
        public bool GreysOnly;
        public Color Target;

        /// <summary>The source brightness that maps to exactly the target colour.</summary>
        public float ReferenceValue;
    }

    /// <summary>A free asset pack EdgePals knows how to import.</summary>
    internal sealed class PackSpec
    {
        public string Id;
        public string DisplayName;
        public string Author;
        public string SourceUrl;
        public string License;
        public string ZipPrefix;
        public string ModelFolderInZip;
        public string[] TextureFilesInZip = new string[0];
        public string LicenseFileInZip = "License.txt";
        public PropSpec[] Props = new PropSpec[0];
        public ColorRemap[] Remap;
    }

    /// <summary>
    /// The packs approved by the user (P03, 2026-10-06) and the models taken from each.
    /// Only the listed files are copied into the project. Add a pack here before importing it.
    /// </summary>
    internal static class EdgePalsPackCatalog
    {
        private static readonly Color Leaf = new Color(0.48f, 0.80f, 0.45f);
        private static readonly Color Caramel = new Color(0.76f, 0.54f, 0.34f);
        private static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        private static readonly Color Sunshine = new Color(1.00f, 0.84f, 0.25f);
        private static readonly Color Lavender = new Color(0.78f, 0.70f, 0.95f);
        private static readonly Color SoftStone = new Color(0.84f, 0.82f, 0.92f);

        public static readonly PackSpec[] Packs =
        {
            new PackSpec
            {
                Id = "KenneyNatureKit",
                DisplayName = "Nature Kit (2.1)",
                Author = "Kenney (www.kenney.nl)",
                SourceUrl = "https://kenney.nl/assets/nature-kit",
                License = "CC0 1.0",
                ZipPrefix = "kenney_nature-kit",
                ModelFolderInZip = "Models/FBX format/",

                // Kenney's teal and orange are recoloured into the meadow palette.
                Remap = MeadowRemap,
                Props = NatureProps
            },
            new PackSpec
            {
                Id = "KenneyPlatformerKit",
                DisplayName = "Platformer Kit (4.1)",
                Author = "Kenney (www.kenney.nl)",
                SourceUrl = "https://kenney.nl/assets/platformer-kit",
                License = "CC0 1.0",
                ZipPrefix = "kenney_platformer-kit",
                ModelFolderInZip = "Models/FBX format/",
                TextureFilesInZip = new[] { "Models/FBX format/Textures/colormap.png" },

                // Its blue-grey rocks and dark poles are moved onto soft stone and coral too.
                Remap = MeadowRemap,
                Props = new[]
                {
                    Tree("tree", 4.0f), Tree("tree-pine", 4.6f),
                    Flower("flowers", 0.5f), Flower("flowers-tall", 0.75f),
                    Bush("plant", 0.7f), Bush("hedge", 1.0f),
                    Grass("grass", 0.35f),
                    Small("mushrooms", 0.6f, 0.4f), Small("rocks", 0.6f, 0.3f), Small("stones", 0.4f, 0.3f),
                    Hero("flag", 2.4f, 0.4f, 1.6f), Hero("sign", 1.3f, 0.5f, 2.2f)
                }
            },
            new PackSpec
            {
                Id = "KayKitForest",
                DisplayName = "KayKit Forest Nature Pack (1.0, free tier)",
                Author = "Kay Lousberg (www.kaylousberg.com)",
                SourceUrl = "https://kaylousberg.itch.io/kaykit-forest",
                License = "CC0 1.0",
                ZipPrefix = "KayKit_Forest_Nature_Pack",
                ModelFolderInZip = "KayKit_Forest_Nature_Pack_1.0_FREE/Assets/fbx(unity)/",
                TextureFilesInZip = new[] { "KayKit_Forest_Nature_Pack_1.0_FREE/Assets/fbx(unity)/forest_texture.png" },
                LicenseFileInZip = "KayKit_Forest_Nature_Pack_1.0_FREE/License.txt",
                Remap = MeadowRemap,

                // Rounded and umbrella trees, pines, bushes, rocks and grass. The bare
                // trees are left out: they read as gloomy in a sunny children's meadow.
                Props = new[]
                {
                    Tree("Tree_1_A_Color1", 4.2f), Tree("Tree_1_B_Color1", 4.6f), Tree("Tree_2_A_Color1", 4.0f),
                    Tree("Tree_2_C_Color1", 4.4f), Tree("Tree_3_A_Color1", 4.8f), Tree("Tree_4_A_Color1", 4.5f),
                    Tree("Tree_4_B_Color1", 3.8f),
                    Bush("Bush_1_A_Color1", 0.9f), Bush("Bush_1_C_Color1", 1.1f), Bush("Bush_2_A_Color1", 0.8f),
                    Bush("Bush_3_A_Color1", 1.0f), Bush("Bush_4_A_Color1", 0.9f),
                    Small("Rock_1_C_Color1", 0.7f, 0.3f), Small("Rock_2_B_Color1", 0.6f, 0.3f), Small("Rock_3_C_Color1", 1.0f, 0.25f),
                    Grass("Grass_1_A_Color1", 0.4f), Grass("Grass_2_A_Color1", 0.45f)
                }
            }
        };

        /// <summary>Sunny Toybox meadow recolouring, shared by every meadow pack so they match.</summary>
        private static ColorRemap[] MeadowRemap => new[]
        {
                    new ColorRemap { HueMin = 80f, HueMax = 200f, Target = Leaf, ReferenceValue = 0.62f },
                    new ColorRemap { HueMin = 12f, HueMax = 45f, Target = Caramel, ReferenceValue = 0.62f },
                    new ColorRemap { HueMin = 340f, HueMax = 12f, Target = Coral, ReferenceValue = 0.75f },
                    new ColorRemap { HueMin = 45f, HueMax = 80f, Target = Sunshine, ReferenceValue = 0.85f },
                    new ColorRemap { HueMin = 240f, HueMax = 340f, Target = Lavender, ReferenceValue = 0.7f },
                    new ColorRemap { HueMin = 200f, HueMax = 240f, Target = SoftStone, ReferenceValue = 0.6f },
                    new ColorRemap { GreysOnly = true, Target = SoftStone, ReferenceValue = 0.55f }
        };

        private static PropSpec[] NatureProps => new[]
                {
                    Tree("tree_oak", 4.2f), Tree("tree_default", 3.8f), Tree("tree_fat", 3.6f),
                    Tree("tree_detailed", 4.4f), Tree("tree_simple", 3.4f),
                    Bush("plant_bush", 0.9f), Bush("plant_bushLarge", 1.3f), Bush("plant_bushDetailed", 1.0f),
                    Flower("flower_redA"), Flower("flower_yellowA"), Flower("flower_purpleA"),
                    Flower("flower_redB"), Flower("flower_yellowB"), Flower("flower_purpleB"),
                    Grass("grass", 0.35f), Grass("grass_large", 0.45f), Grass("grass_leafs", 0.4f),
                    Small("mushroom_red", 0.5f, 0.35f), Small("mushroom_redGroup", 0.45f, 0.35f), Small("mushroom_tanGroup", 0.45f, 0.3f),
                    Small("rock_smallA", 0.45f, 0.3f), Small("rock_smallB", 0.4f, 0.3f), Small("rock_largeA", 1.2f, 0.25f),
                    Small("log", 0.45f, 0.3f), Small("stump_round", 0.5f, 0.3f),

                    // P06 Splashy River (not in the meadow set; EdgePalsWorldContent places them).
                    Riverside("lily_large", PropKind.Grass, 0.08f, 1.4f), Riverside("lily_small", PropKind.Grass, 0.06f, 0.9f),
                    Riverside("rock_tallA", PropKind.Solid, 1.4f), Riverside("rock_tallB", PropKind.Solid, 1.2f),
                    Riverside("stone_tallA", PropKind.Solid, 1.3f), Riverside("log_large", PropKind.Solid, 0.6f),
                    Riverside("canoe", PropKind.Solid, 0.45f, 2.8f)
                };

        public static PackSpec FindForZip(string zipFileName)
        {
            foreach (PackSpec pack in Packs)
            {
                if (zipFileName.StartsWith(pack.ZipPrefix, System.StringComparison.OrdinalIgnoreCase))
                {
                    return pack;
                }
            }

            return null;
        }

        // Placement defaults per kind: trees stand back from the fence, flowers come close.
        private static PropSpec Tree(string file, float height) =>
            new PropSpec { File = file, Kind = PropKind.Tree, Height = height, Weight = 0.6f, MinDistance = 3f, MaxDistance = 14f, Clearance = 1.7f };

        private static PropSpec Bush(string file, float height) =>
            new PropSpec { File = file, Kind = PropKind.Bush, Height = height, Weight = 0.9f, MinDistance = 0.8f, MaxDistance = 6f, Clearance = 0.8f };

        private static PropSpec Flower(string file, float height = 0.45f) =>
            new PropSpec { File = file, Kind = PropKind.Flower, Height = height, Weight = 0.7f, MinDistance = 0.4f, MaxDistance = 6f, Clearance = 0.35f };

        private static PropSpec Grass(string file, float height) =>
            new PropSpec { File = file, Kind = PropKind.Grass, Height = height, Weight = 0.7f, MinDistance = 0.4f, MaxDistance = 7f, Clearance = 0.3f };

        private static PropSpec Small(string file, float height, float weight) =>
            new PropSpec { File = file, Kind = PropKind.Solid, Height = height, Weight = weight, MinDistance = 1f, MaxDistance = 9f, Clearance = 0.6f };

        private static PropSpec Riverside(string file, PropKind kind, float height, float width = 0f) =>
            new PropSpec { File = file, Kind = kind, Height = height, Width = width, Weight = 1f, MinDistance = 1f, MaxDistance = 10f, Clearance = 0.8f, InMeadowSet = false };

        private static PropSpec Hero(string file, float height, float minDistance, float maxDistance) =>
            new PropSpec { File = file, Kind = PropKind.Hero, Height = height, Weight = 1f, MinDistance = minDistance, MaxDistance = maxDistance, Clearance = 0.8f };
    }
}
