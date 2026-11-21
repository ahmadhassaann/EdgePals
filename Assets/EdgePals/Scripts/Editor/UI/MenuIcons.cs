using EdgePals.Cosmetics;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Menu and wardrobe icons (P10), drawn like the HUD icons (<see cref="HudIcons"/>): chunky
    /// rounded shapes with a warm dark outline. Button glyphs are white (the button's disc
    /// gives the colour); content icons are drawn in colour.
    /// </summary>
    internal static class MenuIcons
    {
        private static readonly Color Edge = HudIcons.Edge;
        private static readonly Color White = Color.white;
        private static readonly Vector2 C = new Vector2(0.5f, 0.5f);

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        private static Sdf Ring(Vector2 centre, float radius, float width)
        {
            return p => Mathf.Abs((p - centre).magnitude - radius) - width * 0.5f;
        }

        // -----------------------------------------------------------------
        // Main menu buttons (white glyphs)
        // -----------------------------------------------------------------

        /// <summary>Trophy cup: Grand Prix and Trophies.</summary>
        public static void Trophy(HudCell c)
        {
            Sdf cup = Shape.Union(
                Shape.Intersect(Shape.Circle(V(0.5f, 0.62f), 0.24f), Shape.Box(V(0.5f, 0.52f), V(0.3f, 0.2f))),
                Shape.Box(V(0.5f, 0.70f), V(0.24f, 0.06f), 0.02f),
                Ring(V(0.25f, 0.62f), 0.08f, 0.05f),
                Ring(V(0.75f, 0.62f), 0.08f, 0.05f),
                Shape.Box(V(0.5f, 0.32f), V(0.05f, 0.08f)),
                Shape.Box(V(0.5f, 0.20f), V(0.16f, 0.05f), 0.02f));
            c.Icon(cup, White, Edge, 0.045f);
        }

        public static void Infinity(HudCell c)
        {
            c.Icon(Shape.Union(Ring(V(0.33f, 0.5f), 0.13f, 0.08f), Ring(V(0.67f, 0.5f), 0.13f, 0.08f)), White, Edge, 0.045f);
        }

        public static void Friends(HudCell c)
        {
            Sdf left = Shape.Union(Shape.Circle(V(0.36f, 0.62f), 0.11f), Shape.Intersect(Shape.Circle(V(0.36f, 0.24f), 0.2f), Shape.Box(V(0.36f, 0.36f), V(0.2f, 0.12f))));
            Sdf right = Shape.Union(Shape.Circle(V(0.66f, 0.66f), 0.1f), Shape.Intersect(Shape.Circle(V(0.66f, 0.30f), 0.18f), Shape.Box(V(0.66f, 0.40f), V(0.18f, 0.11f))));
            c.Icon(right, White, Edge, 0.045f);
            c.Icon(left, White, Edge, 0.045f);
        }

        /// <summary>Clothes hanger: Wardrobe.</summary>
        public static void Hanger(HudCell c)
        {
            Sdf hanger = Shape.Union(
                Shape.Arc(V(0.5f, 0.72f), 0.07f, 0.05f, -90f, 180f),
                Shape.Segment(V(0.5f, 0.65f), V(0.5f, 0.58f), 0.025f),
                Shape.Segment(V(0.5f, 0.58f), V(0.16f, 0.34f), 0.035f),
                Shape.Segment(V(0.5f, 0.58f), V(0.84f, 0.34f), 0.035f),
                Shape.Segment(V(0.16f, 0.34f), V(0.84f, 0.34f), 0.035f));
            c.Icon(hanger, White, Edge, 0.045f);
        }

        /// <summary>A peeling star sticker: Stickers.</summary>
        public static void Sticker(HudCell c)
        {
            c.Icon(Shape.Box(C, V(0.32f, 0.32f), 0.08f), White, Edge, 0.045f);
            c.Fill(Shape.Round(Shape.Star(V(0.5f, 0.5f), 5, 0.22f, 0.1f), 0.02f), HudIcons.Gold);
            c.Fill(Shape.Polygon(V(0.62f, 0.18f), V(0.82f, 0.18f), V(0.82f, 0.38f)), new Color(0.85f, 0.85f, 0.9f));
        }

        /// <summary>A wrapped gift box with a bow: the daily gift (P12).</summary>
        public static void Gift(HudCell c)
        {
            Sdf box = Shape.Union(Shape.Box(V(0.5f, 0.36f), V(0.28f, 0.2f), 0.04f), Shape.Box(V(0.5f, 0.6f), V(0.32f, 0.07f), 0.03f));
            c.Icon(box, new Color(1f, 0.48f, 0.42f), Edge, 0.045f);
            c.Fill(Shape.Box(V(0.5f, 0.44f), V(0.05f, 0.27f)), HudIcons.Gold);
            c.Icon(Shape.Union(Ring(V(0.4f, 0.74f), 0.07f, 0.05f), Ring(V(0.6f, 0.74f), 0.07f, 0.05f)), HudIcons.Gold, Edge, 0.035f);
        }

        /// <summary>A shining golden paw: hidden in tracks, gives album stickers (P12).</summary>
        public static void GoldenPaw(HudCell c)
        {
            c.Icon(HudIcons.Paw(V(0.5f, 0.48f), 1.5f), HudIcons.Gold, Edge, 0.045f);
        }

        public static void Lock(HudCell c)
        {
            Sdf shackle = Shape.Arc(V(0.5f, 0.56f), 0.15f, 0.07f, 0f, 180f);
            Sdf body = Shape.Box(V(0.5f, 0.38f), V(0.22f, 0.17f), 0.05f);
            c.Icon(Shape.Union(shackle, Shape.Segment(V(0.35f, 0.56f), V(0.35f, 0.45f), 0.035f),
                Shape.Segment(V(0.65f, 0.56f), V(0.65f, 0.45f), 0.035f), body), White, Edge, 0.045f);
            c.Fill(Shape.Union(Shape.Circle(V(0.5f, 0.40f), 0.045f), Shape.Box(V(0.5f, 0.32f), V(0.02f, 0.05f))), Edge);
        }

        public static void Check(HudCell c)
        {
            c.Icon(Shape.Union(Shape.Segment(V(0.24f, 0.52f), V(0.42f, 0.32f), 0.07f), Shape.Segment(V(0.42f, 0.32f), V(0.78f, 0.72f), 0.07f)),
                White, Edge, 0.045f);
        }

        public static void Cross(HudCell c)
        {
            c.Icon(Shape.Union(Shape.Segment(V(0.28f, 0.28f), V(0.72f, 0.72f), 0.07f), Shape.Segment(V(0.28f, 0.72f), V(0.72f, 0.28f), 0.07f)),
                White, Edge, 0.045f);
        }

        /// <summary>Phone with buzz lines: Vibration.</summary>
        public static void Vibration(HudCell c)
        {
            c.Icon(Shape.Box(C, V(0.13f, 0.24f), 0.04f), White, Edge, 0.045f);
            c.Fill(Shape.Box(V(0.5f, 0.52f), V(0.08f, 0.15f), 0.02f), new Color(0.75f, 0.85f, 1f));
            for (int side = -1; side <= 1; side += 2)
            {
                c.Icon(Shape.Arc(V(0.5f, 0.5f), 0.22f, 0.04f, side < 0 ? 150f : -30f, side < 0 ? 210f : 30f), White, Edge, 0.03f);
                c.Icon(Shape.Arc(V(0.5f, 0.5f), 0.31f, 0.04f, side < 0 ? 155f : -25f, side < 0 ? 205f : 25f), White, Edge, 0.03f);
            }
        }

        /// <summary>Globe: Language.</summary>
        public static void Globe(HudCell c)
        {
            c.Icon(Shape.Circle(C, 0.32f), White, Edge, 0.045f);
            c.Stroke(Shape.Ellipse(C, V(0.14f, 0.31f)), 0.03f, Edge);
            c.Fill(Shape.Box(C, V(0.31f, 0.015f)), Edge);
            c.Fill(Shape.Box(C, V(0.015f, 0.31f)), Edge);
        }

        /// <summary>Raised open hand: left-handed controls.</summary>
        public static void Hand(HudCell c)
        {
            Sdf palm = Shape.Box(V(0.5f, 0.38f), V(0.17f, 0.15f), 0.08f);
            Sdf fingers = Shape.Union(
                Shape.Segment(V(0.38f, 0.48f), V(0.36f, 0.74f), 0.05f),
                Shape.Segment(V(0.47f, 0.50f), V(0.47f, 0.80f), 0.05f),
                Shape.Segment(V(0.56f, 0.50f), V(0.58f, 0.78f), 0.05f),
                Shape.Segment(V(0.64f, 0.46f), V(0.68f, 0.68f), 0.045f),
                Shape.Segment(V(0.36f, 0.34f), V(0.22f, 0.50f), 0.05f));
            c.Icon(Shape.Union(palm, fingers), White, Edge, 0.045f);
        }

        public static void Question(HudCell c)
        {
            Sdf mark = Shape.Union(Shape.Arc(V(0.5f, 0.62f), 0.13f, 0.08f, -60f, 200f),
                Shape.Segment(V(0.56f, 0.51f), V(0.5f, 0.42f), 0.04f), Shape.Circle(V(0.5f, 0.27f), 0.055f));
            c.Icon(mark, White, Edge, 0.045f);
        }

        /// <summary>Heart with an "i": Credits.</summary>
        public static void Info(HudCell c)
        {
            c.Icon(Shape.Round(Shape.Heart(V(0.5f, 0.46f), 0.58f), 0.02f), White, Edge, 0.045f);
            c.Fill(Shape.Union(Shape.Circle(V(0.5f, 0.6f), 0.04f), Shape.Box(V(0.5f, 0.42f), V(0.03f, 0.1f), 0.02f)), Edge);
        }

        /// <summary>Shield with a grown-up and a little one: Parents.</summary>
        public static void Parent(HudCell c)
        {
            Sdf shield = Shape.Round(Shape.Polygon(V(0.18f, 0.80f), V(0.82f, 0.80f), V(0.82f, 0.46f), V(0.5f, 0.12f), V(0.18f, 0.46f)), 0.04f);
            c.Icon(shield, White, Edge, 0.045f);
            c.Fill(Shape.Union(Shape.Circle(V(0.42f, 0.62f), 0.07f), Shape.Box(V(0.42f, 0.42f), V(0.09f, 0.12f), 0.05f)), Edge);
            c.Fill(Shape.Union(Shape.Circle(V(0.62f, 0.52f), 0.05f), Shape.Box(V(0.62f, 0.38f), V(0.06f, 0.08f), 0.04f)), Edge);
        }

        // -----------------------------------------------------------------
        // Difficulty, stats and how-to-play (colour)
        // -----------------------------------------------------------------

        /// <summary>One, two or three paws: Easy, Normal, Hard bots.</summary>
        public static void Paws(HudCell c, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = count == 1 ? 0.5f : count == 2 ? 0.34f + i * 0.32f : 0.24f + i * 0.26f;
                float y = count == 3 && i == 1 ? 0.6f : 0.48f;
                float scale = count == 1 ? 1.5f : count == 2 ? 1.1f : 0.9f;
                Sdf paw = HudIcons.Paw(V(x, y), scale);
                c.Icon(paw, White, Edge, 0.035f);
            }
        }

        public static void StatSpeed(HudCell c) => c.Icon(HudIcons.Bolt(V(0.5f, 0.5f), 1.15f), HudIcons.Gold, Edge);

        public static void StatAgility(HudCell c)
        {
            Sdf arrows = Shape.Union(
                Shape.Segment(V(0.22f, 0.5f), V(0.78f, 0.5f), 0.05f),
                Shape.Round(Shape.Polygon(V(0.12f, 0.5f), V(0.3f, 0.66f), V(0.3f, 0.34f)), 0.02f),
                Shape.Round(Shape.Polygon(V(0.88f, 0.5f), V(0.7f, 0.66f), V(0.7f, 0.34f)), 0.02f));
            c.Icon(arrows, HudIcons.Mint, Edge);
        }

        public static void StatJump(HudCell c)
        {
            Sdf up = Shape.Union(Shape.Segment(V(0.5f, 0.22f), V(0.5f, 0.66f), 0.06f),
                Shape.Round(Shape.Polygon(V(0.5f, 0.86f), V(0.72f, 0.6f), V(0.28f, 0.6f)), 0.03f));
            c.Icon(up, HudIcons.Sky, Edge);
        }

        /// <summary>A hand with arrows: how to play (0 left/right, 1 up, 2 down, 3 double tap).</summary>
        public static void Gesture(HudCell c, int kind)
        {
            Sdf finger = Shape.Union(Shape.Segment(V(0.5f, 0.2f), V(0.5f, 0.44f), 0.07f), Shape.Circle(V(0.5f, 0.18f), 0.12f));
            c.Icon(finger, new Color(1f, 0.88f, 0.75f), Edge);
            Color arrow = HudIcons.Coral;
            switch (kind)
            {
                case 0:
                    c.Icon(Shape.Union(Shape.Segment(V(0.18f, 0.7f), V(0.82f, 0.7f), 0.04f),
                        Shape.Polygon(V(0.1f, 0.7f), V(0.24f, 0.8f), V(0.24f, 0.6f)), Shape.Polygon(V(0.9f, 0.7f), V(0.76f, 0.8f), V(0.76f, 0.6f))), arrow, Edge, 0.03f);
                    break;
                case 1:
                    c.Icon(Shape.Union(Shape.Segment(V(0.5f, 0.55f), V(0.5f, 0.8f), 0.04f), Shape.Polygon(V(0.5f, 0.92f), V(0.62f, 0.76f), V(0.38f, 0.76f))), arrow, Edge, 0.03f);
                    break;
                case 2:
                    c.Icon(Shape.Union(Shape.Segment(V(0.78f, 0.8f), V(0.78f, 0.5f), 0.04f), Shape.Polygon(V(0.78f, 0.38f), V(0.9f, 0.54f), V(0.66f, 0.54f))), arrow, Edge, 0.03f);
                    break;
                default:
                    c.Icon(Ring(V(0.5f, 0.2f), 0.2f, 0.035f), arrow, Edge, 0.025f);
                    c.Icon(Ring(V(0.5f, 0.2f), 0.29f, 0.035f), arrow, Edge, 0.025f);
                    break;
            }
        }

        // -----------------------------------------------------------------
        // Wardrobe tabs and items (colour)
        // -----------------------------------------------------------------

        public static void Cosmetic(HudCell c, CosmeticSpec item)
        {
            switch (item.Slot)
            {
                case CosmeticSlot.Hat:
                    Hat(c, item.Shape, item.A, item.B);
                    break;
                case CosmeticSlot.Glasses:
                    Glasses(c, item.Shape, item.A, item.B);
                    break;
                case CosmeticSlot.Neck:
                    Neck(c, item.Shape, item.A, item.B);
                    break;
                case CosmeticSlot.FurColour:
                    c.Icon(Shape.Circle(C, 0.38f), item.A, Edge);
                    c.Fill(HudIcons.Paw(V(0.5f, 0.47f), 1.25f), A(Edge, 0.35f));
                    break;
                case CosmeticSlot.Trail:
                    Trail(c, item);
                    break;
                default:
                    Dance(c, item.Dance);
                    break;
            }
        }

        public static void Hat(HudCell c, int shape, Color a, Color b)
        {
            switch (shape)
            {
                case 0:
                    c.Icon(Shape.Round(Shape.Polygon(V(0.28f, 0.22f), V(0.5f, 0.78f), V(0.72f, 0.22f)), 0.03f), a, Edge);
                    c.Fill(Shape.Intersect(Shape.Box(V(0.5f, 0.45f), V(0.3f, 0.05f)), Shape.Polygon(V(0.28f, 0.22f), V(0.5f, 0.78f), V(0.72f, 0.22f))), b);
                    c.Icon(Shape.Circle(V(0.5f, 0.8f), 0.07f), b, Edge);
                    break;
                case 1:
                    c.Icon(Shape.Intersect(Shape.Circle(V(0.5f, 0.35f), 0.3f), Shape.Box(V(0.5f, 0.55f), V(0.32f, 0.22f))), a, Edge);
                    c.Icon(Shape.Box(V(0.5f, 0.32f), V(0.32f, 0.07f), 0.04f), b, Edge);
                    c.Icon(Shape.Circle(V(0.5f, 0.72f), 0.08f), b, Edge);
                    break;
                case 2:
                    c.Icon(Shape.Box(V(0.5f, 0.45f), V(0.36f, 0.04f), 0.03f), b, Edge, 0.03f);
                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 p = V(0.18f + i * 0.16f, 0.5f + (i % 2) * 0.06f);
                        Color petal = i % 2 == 0 ? a : HudIcons.Gold;
                        c.Icon(Shape.Round(Shape.Star(p, 5, 0.08f, 0.05f), 0.015f), petal, Edge, 0.025f);
                        c.Fill(Shape.Circle(p, 0.025f), White);
                    }

                    break;
                case 3:
                    c.Icon(Shape.Box(V(0.5f, 0.25f), V(0.32f, 0.05f), 0.03f), a, Edge);
                    c.Icon(Shape.Box(V(0.5f, 0.52f), V(0.18f, 0.25f), 0.03f), a, Edge);
                    c.Fill(Shape.Box(V(0.5f, 0.36f), V(0.18f, 0.045f)), b);
                    break;
                default:
                    Sdf crown = Shape.Round(Shape.Polygon(V(0.2f, 0.25f), V(0.8f, 0.25f), V(0.84f, 0.66f), V(0.66f, 0.48f), V(0.5f, 0.74f),
                        V(0.34f, 0.48f), V(0.16f, 0.66f)), 0.025f);
                    c.Icon(crown, a, Edge);
                    c.Fill(Shape.Circle(V(0.5f, 0.38f), 0.06f), b);
                    c.Fill(Shape.Circle(V(0.3f, 0.36f), 0.04f), HudIcons.Coral);
                    c.Fill(Shape.Circle(V(0.7f, 0.36f), 0.04f), HudIcons.Coral);
                    break;
            }
        }

        public static void Glasses(HudCell c, int shape, Color frame, Color lens)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 centre = V(0.5f + side * 0.19f, 0.5f);
                Sdf rim = shape == 1 ? Shape.Round(Shape.Star(centre, 5, 0.17f, 0.09f), 0.02f)
                    : shape == 2 ? Shape.Round(Shape.Heart(centre + V(0f, 0.01f), 0.28f), 0.01f)
                    : shape == 3 ? Shape.Box(centre, V(0.15f, 0.1f), 0.06f)
                    : Shape.Circle(centre, 0.14f);
                c.Icon(rim, frame, Edge, 0.03f);
                c.Fill(Shape.Round(rim, -0.035f), lens);
            }

            c.Icon(Shape.Segment(V(0.43f, 0.55f), V(0.57f, 0.55f), 0.025f), frame, Edge, 0.025f);
        }

        public static void Neck(HudCell c, int shape, Color a, Color b)
        {
            switch (shape)
            {
                case 0:
                    c.Icon(Shape.Box(V(0.5f, 0.6f), V(0.32f, 0.09f), 0.07f), a, Edge);
                    c.Icon(Shape.Round(Shape.Polygon(V(0.56f, 0.55f), V(0.7f, 0.55f), V(0.72f, 0.18f), V(0.58f, 0.2f)), 0.03f), a, Edge);
                    c.Fill(Shape.Box(V(0.65f, 0.26f), V(0.06f, 0.025f)), b);
                    c.Fill(Shape.Box(V(0.36f, 0.6f), V(0.03f, 0.08f)), b);
                    break;
                case 1:
                    c.Icon(Shape.Round(Shape.Polygon(V(0.5f, 0.5f), V(0.18f, 0.7f), V(0.18f, 0.3f)), 0.04f), a, Edge);
                    c.Icon(Shape.Round(Shape.Polygon(V(0.5f, 0.5f), V(0.82f, 0.7f), V(0.82f, 0.3f)), 0.04f), a, Edge);
                    c.Icon(Shape.Circle(V(0.5f, 0.5f), 0.08f), b, Edge);
                    break;
                case 2:
                    c.Icon(Shape.Round(Shape.Polygon(V(0.18f, 0.66f), V(0.82f, 0.66f), V(0.5f, 0.22f)), 0.04f), a, Edge);
                    c.Fill(Shape.Circle(V(0.4f, 0.55f), 0.035f), b);
                    c.Fill(Shape.Circle(V(0.6f, 0.55f), 0.035f), b);
                    c.Fill(Shape.Circle(V(0.5f, 0.4f), 0.035f), b);
                    break;
                default:
                    c.Icon(Shape.Arc(V(0.5f, 0.72f), 0.3f, 0.09f, 200f, 340f), a, Edge);
                    c.Icon(Shape.Circle(V(0.5f, 0.32f), 0.12f), b, Edge);
                    c.Fill(Shape.Box(V(0.5f, 0.3f), V(0.06f, 0.015f)), Edge);
                    break;
            }
        }

        private static void Trail(HudCell c, CosmeticSpec item)
        {
            for (int band = 0; band < 3; band++)
            {
                Color colour = item.Rainbow
                    ? (band == 0 ? HudIcons.Coral : band == 1 ? HudIcons.Gold : HudIcons.Sky)
                    : Color.Lerp(item.A, item.B, band / 2f);
                c.Icon(Shape.Arc(V(0.62f, 0.12f + band * 0.0f), 0.5f - band * 0.1f, 0.08f, 100f, 160f), colour, Edge, 0.02f);
            }

            c.Icon(Shape.Round(Shape.Star(V(0.66f, 0.66f), 4, 0.13f, 0.04f), 0.01f), White, Edge, 0.025f);
        }

        /// <summary>A little dancing paw with motion marks that show the dance.</summary>
        public static void Dance(HudCell c, PetDance dance)
        {
            c.Icon(HudIcons.Paw(V(0.5f, 0.42f), 1.25f), HudIcons.Lavender, Edge);
            Color mark = HudIcons.Coral;
            switch (dance)
            {
                case PetDance.Spin:
                    c.Icon(Shape.Arc(V(0.5f, 0.48f), 0.36f, 0.045f, 30f, 150f), mark, Edge, 0.02f);
                    break;
                case PetDance.TailSwirl:
                    c.Icon(Shape.Arc(V(0.78f, 0.74f), 0.1f, 0.04f, -90f, 180f), mark, Edge, 0.02f);
                    c.Icon(Shape.Arc(V(0.22f, 0.74f), 0.1f, 0.04f, 0f, 270f), mark, Edge, 0.02f);
                    break;
                case PetDance.BunnyHops:
                    c.Icon(Shape.Arc(V(0.3f, 0.72f), 0.12f, 0.04f, 20f, 160f), mark, Edge, 0.02f);
                    c.Icon(Shape.Arc(V(0.7f, 0.72f), 0.12f, 0.04f, 20f, 160f), mark, Edge, 0.02f);
                    break;
                case PetDance.Wiggle:
                    c.Icon(Shape.Union(Shape.Segment(V(0.14f, 0.8f), V(0.3f, 0.7f), 0.03f), Shape.Segment(V(0.3f, 0.7f), V(0.46f, 0.8f), 0.03f),
                        Shape.Segment(V(0.54f, 0.8f), V(0.7f, 0.7f), 0.03f), Shape.Segment(V(0.7f, 0.7f), V(0.86f, 0.8f), 0.03f)), mark, Edge, 0.02f);
                    break;
                case PetDance.HappyJump:
                    c.Icon(Shape.Round(Shape.Polygon(V(0.5f, 0.92f), V(0.64f, 0.76f), V(0.36f, 0.76f)), 0.02f), mark, Edge, 0.02f);
                    c.Icon(Shape.Round(Shape.Star(V(0.8f, 0.8f), 4, 0.09f, 0.03f), 0.01f), HudIcons.Gold, Edge, 0.02f);
                    break;
                default:
                    c.Icon(Shape.Union(Shape.Segment(V(0.12f, 0.78f), V(0.3f, 0.78f), 0.03f), Shape.Polygon(V(0.06f, 0.78f), V(0.16f, 0.86f), V(0.16f, 0.7f)),
                        Shape.Segment(V(0.7f, 0.78f), V(0.88f, 0.78f), 0.03f), Shape.Polygon(V(0.94f, 0.78f), V(0.84f, 0.86f), V(0.84f, 0.7f))), mark, Edge, 0.02f);
                    break;
            }
        }

        /// <summary>Wardrobe tab icons, one per slot.</summary>
        public static void Tab(HudCell c, CosmeticSlot slot)
        {
            switch (slot)
            {
                case CosmeticSlot.Hat:
                    Hat(c, 0, HudIcons.Coral, HudIcons.Gold);
                    break;
                case CosmeticSlot.Glasses:
                    Glasses(c, 0, new Color(0.35f, 0.25f, 0.2f), new Color(0.75f, 0.9f, 1f));
                    break;
                case CosmeticSlot.Neck:
                    Neck(c, 1, HudIcons.Sky, new Color(0.3f, 0.4f, 0.8f));
                    break;
                case CosmeticSlot.FurColour:
                    c.Icon(Shape.Circle(V(0.38f, 0.42f), 0.2f), new Color(1f, 0.78f, 0.82f), Edge);
                    c.Icon(Shape.Circle(V(0.62f, 0.42f), 0.2f), new Color(0.78f, 1f, 0.88f), Edge);
                    c.Icon(Shape.Circle(V(0.5f, 0.64f), 0.2f), new Color(0.85f, 0.8f, 1f), Edge);
                    break;
                case CosmeticSlot.Trail:
                    Trail(c, new CosmeticSpec { Rainbow = true });
                    break;
                default:
                    Dance(c, PetDance.HappyJump);
                    break;
            }
        }
    }
}
