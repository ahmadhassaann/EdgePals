using EdgePals.Data;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// The generated HUD icon set, drawn with <see cref="HudCell"/>: rounded, chunky shapes
    /// with a warm dark outline, in the Sunny Toybox palette. Shapes that are tinted at
    /// runtime (panel, circle, ring, glow, medals, confetti) are drawn white/grey.
    /// </summary>
    internal static class HudIcons
    {
        public static readonly Color Edge = new Color(0.30f, 0.20f, 0.14f);
        public static readonly Color Gold = new Color(1f, 0.80f, 0.20f);
        public static readonly Color GoldLight = new Color(1f, 0.90f, 0.45f);
        public static readonly Color GoldDark = new Color(0.86f, 0.55f, 0.10f);
        public static readonly Color Coral = new Color(1f, 0.45f, 0.45f);
        public static readonly Color Mint = new Color(0.45f, 0.86f, 0.70f);
        public static readonly Color Sky = new Color(0.40f, 0.72f, 0.98f);
        public static readonly Color Lavender = new Color(0.70f, 0.58f, 0.95f);
        public static readonly Color White = Color.white;
        private static readonly Vector2 C = new Vector2(0.5f, 0.5f);

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // -----------------------------------------------------------------
        // Shapes tinted at runtime
        // -----------------------------------------------------------------

        public static void Panel(HudCell c) => c.Fill(Shape.Box(C, V(0.49f, 0.49f), 0.22f), White);

        public static void Circle(HudCell c) => c.Fill(Shape.Circle(C, 0.47f), White);

        public static void Ring(HudCell c) => c.Stroke(Shape.Circle(C, 0.41f), 0.11f, White);

        public static void Glow(HudCell c) => c.Glow(C, 0.49f, White);

        public static void ConfettiRect(HudCell c) => c.Fill(Shape.Box(C, V(0.2f, 0.32f), 0.04f), White);

        public static void ConfettiDot(HudCell c) => c.Fill(Shape.Circle(C, 0.24f), White);

        public static void ConfettiStrip(HudCell c) =>
            c.Fill(Shape.Arc(V(0.5f, 0.2f), 0.32f, 0.11f, 40f, 140f), White);

        /// <summary>Four medal shapes so the place never depends on colour: rosette, shield, hexagon, rounded tag.</summary>
        public static void Medal(HudCell c, int place)
        {
            Color shade = new Color(0.86f, 0.86f, 0.86f);
            switch (place)
            {
                case 1:
                {
                    Sdf ribbons = Shape.Union(
                        Shape.Polygon(V(0.30f, 0.40f), V(0.44f, 0.36f), V(0.36f, 0.04f), V(0.28f, 0.12f), V(0.20f, 0.06f)),
                        Shape.Polygon(V(0.56f, 0.36f), V(0.70f, 0.40f), V(0.80f, 0.06f), V(0.72f, 0.12f), V(0.64f, 0.04f)));
                    c.Icon(ribbons, shade, Edge);
                    var bumps = new Sdf[13];
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI / 6f;
                        bumps[i] = Shape.Circle(V(0.5f, 0.58f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.30f, 0.09f);
                    }

                    bumps[12] = Shape.Circle(V(0.5f, 0.58f), 0.32f);
                    c.Icon(Shape.Union(bumps), White, Edge);
                    c.Fill(Shape.Circle(V(0.5f, 0.58f), 0.25f), shade);
                    break;
                }

                case 2:
                {
                    Sdf shield = Shape.Round(Shape.Polygon(V(0.16f, 0.82f), V(0.84f, 0.82f), V(0.84f, 0.45f), V(0.5f, 0.10f),
                        V(0.16f, 0.45f)), 0.04f);
                    c.Icon(shield, White, Edge);
                    c.Fill(Shape.Round(Shape.Polygon(V(0.26f, 0.73f), V(0.74f, 0.73f), V(0.74f, 0.47f), V(0.5f, 0.22f),
                        V(0.26f, 0.47f)), 0.03f), shade);
                    break;
                }

                case 3:
                    c.Icon(Shape.Round(Shape.Regular(C, 6, 0.38f, 30f), 0.04f), White, Edge);
                    c.Fill(Shape.Round(Shape.Regular(C, 6, 0.28f, 30f), 0.03f), shade);
                    break;

                default:
                    c.Icon(Shape.Box(C, V(0.38f, 0.38f), 0.12f), White, Edge);
                    c.Fill(Shape.Box(C, V(0.29f, 0.29f), 0.08f), shade);
                    break;
            }
        }

        // -----------------------------------------------------------------
        // Collectibles and status
        // -----------------------------------------------------------------

        internal static Sdf Paw(Vector2 centre, float scale)
        {
            return Shape.Union(
                Shape.Ellipse(centre + V(0f, -0.06f) * scale, V(0.13f, 0.10f) * scale),
                Shape.Circle(centre + V(-0.14f, 0.07f) * scale, 0.055f * scale),
                Shape.Circle(centre + V(-0.05f, 0.14f) * scale, 0.055f * scale),
                Shape.Circle(centre + V(0.05f, 0.14f) * scale, 0.055f * scale),
                Shape.Circle(centre + V(0.14f, 0.07f) * scale, 0.055f * scale));
        }

        public static void Coin(HudCell c)
        {
            c.Icon(Shape.Circle(C, 0.42f), Gold, Edge);
            c.Fill(Shape.Circle(C, 0.33f), GoldLight);
            c.Fill(Paw(V(0.5f, 0.49f), 1.15f), GoldDark);
            c.Fill(Shape.Ellipse(V(0.33f, 0.70f), V(0.07f, 0.04f)), A(White, 0.7f));
        }

        private static Sdf StarShape(float scale = 1f) =>
            Shape.Round(Shape.Star(V(0.5f, 0.48f), 5, 0.40f * scale, 0.19f * scale), 0.03f);

        public static void Star(HudCell c)
        {
            c.Icon(StarShape(), Gold, Edge);
            c.Fill(Shape.Round(Shape.Star(V(0.5f, 0.50f), 5, 0.24f, 0.11f), 0.02f), GoldLight);
            c.Fill(Shape.Ellipse(V(0.40f, 0.62f), V(0.05f, 0.03f)), A(White, 0.8f));
        }

        public static void StarEmpty(HudCell c)
        {
            c.Fill(StarShape(), A(White, 0.35f));
            c.Stroke(StarShape(), 0.05f, Edge);
        }

        public static void Heart(HudCell c)
        {
            Sdf heart = Shape.Heart(V(0.5f, 0.46f), 0.62f);
            c.Icon(Shape.Round(heart, 0.02f), Coral, Edge);
            c.Fill(Paw(V(0.5f, 0.47f), 0.95f), A(White, 0.85f));
            c.Fill(Shape.Ellipse(V(0.33f, 0.66f), V(0.06f, 0.04f)), A(White, 0.7f));
        }

        public static void HeartEmpty(HudCell c)
        {
            Sdf heart = Shape.Round(Shape.Heart(V(0.5f, 0.46f), 0.62f), 0.02f);
            c.Fill(heart, A(White, 0.35f));
            c.Stroke(heart, 0.05f, Edge);
        }

        public static void Shield(HudCell c)
        {
            c.Icon(Shape.Circle(C, 0.40f), new Color(0.62f, 0.86f, 1f, 0.9f), new Color(0.18f, 0.40f, 0.62f));
            c.Fill(Shape.Arc(C, 0.30f, 0.06f, 110f, 170f), A(White, 0.9f));
            c.Fill(Paw(V(0.52f, 0.47f), 1.0f), White);
        }

        // -----------------------------------------------------------------
        // Buttons (white glyph, dark outline; the button behind gives the colour)
        // -----------------------------------------------------------------

        public static void Pause(HudCell c) =>
            c.Icon(Shape.Union(Shape.Box(V(0.38f, 0.5f), V(0.07f, 0.24f), 0.05f), Shape.Box(V(0.62f, 0.5f), V(0.07f, 0.24f), 0.05f)),
                White, Edge, 0.045f);

        public static void Play(HudCell c) =>
            c.Icon(Shape.Round(Shape.Polygon(V(0.38f, 0.28f), V(0.72f, 0.5f), V(0.38f, 0.72f)), 0.05f), White, Edge, 0.045f);

        public static void Restart(HudCell c)
        {
            Sdf arc = Shape.Arc(C, 0.24f, 0.09f, 60f, 340f);
            Sdf head = Shape.Round(Shape.Polygon(V(0.56f, 0.60f), V(0.82f, 0.62f), V(0.68f, 0.84f)), 0.02f);
            c.Icon(Shape.Union(arc, head), White, Edge, 0.045f);
        }

        public static void Gear(HudCell c)
        {
            var teeth = new Sdf[9];
            for (int i = 0; i < 8; i++)
            {
                teeth[i] = Shape.Rotate(Shape.Box(V(0.5f, 0.76f), V(0.06f, 0.07f), 0.02f), C, i * 45f);
            }

            teeth[8] = Shape.Circle(C, 0.25f);
            c.Icon(Shape.Subtract(Shape.Union(teeth), Shape.Circle(C, 0.10f)), White, Edge, 0.045f);
        }

        public static void Home(HudCell c)
        {
            Sdf roof = Shape.Round(Shape.Polygon(V(0.18f, 0.52f), V(0.5f, 0.80f), V(0.82f, 0.52f)), 0.03f);
            Sdf body = Shape.Box(V(0.5f, 0.38f), V(0.22f, 0.17f), 0.03f);
            Sdf door = Shape.Box(V(0.5f, 0.30f), V(0.06f, 0.09f), 0.02f);
            c.Icon(Shape.Subtract(Shape.Union(roof, body), door), White, Edge, 0.045f);
        }

        public static void Back(HudCell c)
        {
            Sdf shaft = Shape.Segment(V(0.38f, 0.5f), V(0.76f, 0.5f), 0.07f);
            Sdf head = Shape.Round(Shape.Polygon(V(0.22f, 0.5f), V(0.46f, 0.72f), V(0.46f, 0.28f)), 0.03f);
            c.Icon(Shape.Union(shaft, head), White, Edge, 0.045f);
        }

        /// <summary>P15: the tutorial's ghost hand (pointing finger up).</summary>
        public static void Hand(HudCell c)
        {
            Sdf palm = Shape.Box(V(0.5f, 0.34f), V(0.17f, 0.15f), 0.08f);
            Sdf fingers = Shape.Union(
                Shape.Segment(V(0.47f, 0.46f), V(0.47f, 0.84f), 0.055f),
                Shape.Segment(V(0.57f, 0.44f), V(0.59f, 0.58f), 0.05f),
                Shape.Segment(V(0.65f, 0.40f), V(0.67f, 0.52f), 0.045f),
                Shape.Segment(V(0.36f, 0.30f), V(0.24f, 0.46f), 0.05f));
            c.Icon(Shape.Union(palm, fingers), White, Edge, 0.045f);
        }

        /// <summary>P15: a chunky up arrow for the tap controls (rotated for the other directions).</summary>
        public static void Arrow(HudCell c)
        {
            Sdf shaft = Shape.Segment(V(0.5f, 0.26f), V(0.5f, 0.6f), 0.08f);
            Sdf head = Shape.Round(Shape.Polygon(V(0.5f, 0.8f), V(0.74f, 0.52f), V(0.26f, 0.52f)), 0.03f);
            c.Icon(Shape.Union(shaft, head), White, Edge, 0.045f);
        }

        public static void Music(HudCell c)
        {
            Sdf note = Shape.Union(
                Shape.Ellipse(V(0.34f, 0.30f), V(0.11f, 0.08f)),
                Shape.Ellipse(V(0.66f, 0.36f), V(0.11f, 0.08f)),
                Shape.Segment(V(0.43f, 0.31f), V(0.43f, 0.74f), 0.035f),
                Shape.Segment(V(0.75f, 0.37f), V(0.75f, 0.80f), 0.035f),
                Shape.Segment(V(0.43f, 0.74f), V(0.75f, 0.80f), 0.05f));
            c.Icon(note, White, Edge, 0.045f);
        }

        public static void Sound(HudCell c)
        {
            Sdf speaker = Shape.Union(
                Shape.Box(V(0.27f, 0.5f), V(0.08f, 0.10f), 0.02f),
                Shape.Round(Shape.Polygon(V(0.30f, 0.42f), V(0.50f, 0.26f), V(0.50f, 0.74f), V(0.30f, 0.58f)), 0.02f),
                Shape.Arc(V(0.50f, 0.5f), 0.12f, 0.06f, -45f, 45f),
                Shape.Arc(V(0.50f, 0.5f), 0.24f, 0.06f, -45f, 45f));
            c.Icon(speaker, White, Edge, 0.045f);
        }

        public static void Sparkle(HudCell c)
        {
            c.Icon(Shape.Round(Shape.Star(V(0.45f, 0.45f), 4, 0.32f, 0.09f), 0.02f), White, Edge, 0.045f);
            c.Icon(Shape.Round(Shape.Star(V(0.74f, 0.74f), 4, 0.13f, 0.04f), 0.01f), White, Edge, 0.035f);
        }

        // -----------------------------------------------------------------
        // Progress bar and speedometer
        // -----------------------------------------------------------------

        public static void Flag(HudCell c)
        {
            c.Icon(Shape.Segment(V(0.32f, 0.10f), V(0.32f, 0.88f), 0.04f), new Color(0.55f, 0.40f, 0.30f), Edge);
            c.Icon(Shape.Round(Shape.Polygon(V(0.36f, 0.86f), V(0.80f, 0.72f), V(0.36f, 0.56f)), 0.02f), Mint, Edge);
        }

        public static void FinishFlag(HudCell c)
        {
            c.Icon(Shape.Segment(V(0.24f, 0.08f), V(0.24f, 0.90f), 0.04f), new Color(0.55f, 0.40f, 0.30f), Edge);
            Sdf cloth = Shape.Box(V(0.54f, 0.70f), V(0.26f, 0.18f), 0.03f);
            c.Icon(cloth, White, Edge);
            for (int x = 0; x < 4; x++)
            {
                for (int y = 0; y < 3; y++)
                {
                    if ((x + y) % 2 == 0)
                    {
                        Vector2 centre = V(0.34f + x * 0.13f + 0.005f, 0.58f + y * 0.12f + 0.005f);
                        c.Fill(Shape.Intersect(Shape.Box(centre, V(0.065f, 0.06f)), cloth), new Color(0.2f, 0.18f, 0.2f));
                    }
                }
            }
        }

        /// <summary>A half dial: mint to yellow to coral arc with ticks and a paw hub. Centre at the cell centre.</summary>
        public static void Dial(HudCell c)
        {
            c.Icon(Shape.Intersect(Shape.Circle(C, 0.46f), Shape.Box(V(0.5f, 0.70f), V(0.5f, 0.24f))), White, Edge);
            for (int i = 0; i < 18; i++)
            {
                float from = 180f - i * 10f;
                Color colour = i < 9 ? Color.Lerp(Mint, Gold, i / 8f) : Color.Lerp(Gold, Coral, (i - 9) / 8f);
                c.Fill(Shape.Arc(C, 0.37f, 0.09f, from - 10.5f, from), colour);
            }

            for (int i = 0; i <= 6; i++)
            {
                float a = (180f - i * 30f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                c.Fill(Shape.Segment(C + dir * 0.24f, C + dir * 0.29f, 0.012f), Edge);
            }

            c.Icon(Shape.Circle(C, 0.08f), GoldDark, Edge);
        }

        /// <summary>Pointing straight up from the centre; the sprite pivot is the cell centre.</summary>
        public static void Needle(HudCell c)
        {
            Sdf needle = Shape.Round(Shape.Polygon(V(0.47f, 0.5f), V(0.5f, 0.86f), V(0.53f, 0.5f)), 0.012f);
            c.Icon(needle, Coral, Edge, 0.02f);
            c.Icon(Shape.Circle(C, 0.05f), GoldDark, Edge, 0.02f);
        }

        // -----------------------------------------------------------------
        // Pets
        // -----------------------------------------------------------------

        /// <summary>A round, friendly head for the progress bar, standings and callouts.</summary>
        public static void PetHead(HudCell c, PetSpecies species, Color primary, Color secondary, Color accent, bool perkyEars)
        {
            Vector2 face = V(0.5f, 0.44f);
            switch (species)
            {
                case PetSpecies.Cat:
                    c.Icon(Shape.Round(Shape.Polygon(V(0.18f, 0.56f), V(0.24f, 0.90f), V(0.44f, 0.70f)), 0.03f), primary, Edge);
                    c.Icon(Shape.Round(Shape.Polygon(V(0.82f, 0.56f), V(0.76f, 0.90f), V(0.56f, 0.70f)), 0.03f), primary, Edge);
                    break;
                case PetSpecies.Bunny:
                    c.Icon(Shape.Ellipse(V(0.36f, 0.78f), V(0.08f, 0.20f)), primary, Edge);
                    c.Icon(Shape.Ellipse(V(0.64f, 0.78f), V(0.08f, 0.20f)), primary, Edge);
                    c.Fill(Shape.Ellipse(V(0.36f, 0.78f), V(0.04f, 0.14f)), accent);
                    c.Fill(Shape.Ellipse(V(0.64f, 0.78f), V(0.04f, 0.14f)), accent);
                    break;
                default:
                    if (perkyEars)
                    {
                        // Rounded, tilted-out ears: clearly a dog's, not a cat's points.
                        c.Icon(Shape.Rotate(Shape.Ellipse(V(0.22f, 0.72f), V(0.10f, 0.16f)), V(0.22f, 0.72f), 30f), accent, Edge);
                        c.Icon(Shape.Rotate(Shape.Ellipse(V(0.78f, 0.72f), V(0.10f, 0.16f)), V(0.78f, 0.72f), -30f), accent, Edge);
                    }

                    break;
            }

            c.Icon(Shape.Ellipse(face, V(0.36f, 0.32f)), primary, Edge);

            if (species == PetSpecies.Puppy && !perkyEars)
            {
                // Floppy ears hang over the sides of the face.
                c.Icon(Shape.Rotate(Shape.Ellipse(V(0.17f, 0.46f), V(0.09f, 0.19f)), V(0.17f, 0.60f), -18f), accent, Edge);
                c.Icon(Shape.Rotate(Shape.Ellipse(V(0.83f, 0.46f), V(0.09f, 0.19f)), V(0.83f, 0.60f), 18f), accent, Edge);
            }

            if (species == PetSpecies.Puppy && perkyEars)
            {
                // A patch over one eye: the second puppy's mark.
                c.Fill(Shape.Intersect(Shape.Ellipse(V(0.65f, 0.50f), V(0.12f, 0.11f)), Shape.Ellipse(face, V(0.36f, 0.32f))), accent);
            }

            c.Fill(Shape.Ellipse(V(0.5f, 0.33f), V(0.17f, 0.12f)), secondary);
            c.Fill(Shape.Circle(V(0.36f, 0.48f), 0.055f), Edge);
            c.Fill(Shape.Circle(V(0.64f, 0.48f), 0.055f), Edge);
            c.Fill(Shape.Circle(V(0.375f, 0.50f), 0.02f), White);
            c.Fill(Shape.Circle(V(0.655f, 0.50f), 0.02f), White);
            c.Fill(Shape.Ellipse(V(0.5f, 0.37f), V(0.05f, 0.035f)), Edge);
            c.Fill(Shape.Arc(V(0.5f, 0.31f), 0.05f, 0.02f, 200f, 340f), Edge);
            c.Fill(Shape.Ellipse(V(0.26f, 0.36f), V(0.05f, 0.03f)), A(Coral, 0.55f));
            c.Fill(Shape.Ellipse(V(0.74f, 0.36f), V(0.05f, 0.03f)), A(Coral, 0.55f));
        }

        public static void FallbackHead(HudCell c)
        {
            c.Icon(Shape.Circle(C, 0.40f), Mint, Edge);
            c.Fill(Paw(V(0.5f, 0.48f), 1.3f), White);
        }

        // -----------------------------------------------------------------
        // Worlds
        // -----------------------------------------------------------------

        private static void Badge(HudCell c, Color background)
        {
            c.Icon(Shape.Circle(C, 0.43f), background, Edge);
        }

        private static Sdf InBadge(Sdf shape) => Shape.Intersect(shape, Shape.Circle(C, 0.43f));

        public static void WorldMeadow(HudCell c)
        {
            Badge(c, new Color(0.62f, 0.86f, 0.98f));
            c.Fill(Shape.Circle(V(0.66f, 0.66f), 0.10f), Gold);
            c.Fill(InBadge(Shape.Ellipse(V(0.32f, 0.20f), V(0.42f, 0.26f))), new Color(0.45f, 0.78f, 0.38f));
            c.Fill(InBadge(Shape.Ellipse(V(0.74f, 0.14f), V(0.40f, 0.24f))), new Color(0.56f, 0.86f, 0.45f));
            c.Fill(Shape.Circle(V(0.40f, 0.42f), 0.045f), Coral);
            c.Fill(Shape.Circle(V(0.40f, 0.42f), 0.018f), Gold);
        }

        public static void WorldRiver(HudCell c)
        {
            Badge(c, new Color(0.45f, 0.74f, 0.96f));
            c.Fill(InBadge(Shape.Box(V(0.5f, 0.18f), V(0.5f, 0.20f))), new Color(0.30f, 0.58f, 0.90f));
            for (int i = 0; i < 3; i++)
            {
                float y = 0.30f + i * 0.14f;
                c.Fill(InBadge(Shape.Union(Shape.Arc(V(0.30f, y), 0.10f, 0.04f, 20f, 160f),
                    Shape.Arc(V(0.52f, y), 0.10f, 0.04f, 20f, 160f), Shape.Arc(V(0.74f, y), 0.10f, 0.04f, 20f, 160f))), White);
            }
        }

        public static void WorldSnow(HudCell c)
        {
            Badge(c, new Color(0.78f, 0.90f, 1f));
            Sdf mountain = Shape.Round(Shape.Polygon(V(0.12f, 0.20f), V(0.5f, 0.74f), V(0.88f, 0.20f)), 0.02f);
            c.Fill(InBadge(mountain), new Color(0.56f, 0.64f, 0.82f));
            c.Fill(Shape.Round(Shape.Polygon(V(0.39f, 0.58f), V(0.5f, 0.74f), V(0.61f, 0.58f), V(0.55f, 0.61f), V(0.5f, 0.56f),
                V(0.45f, 0.61f)), 0.01f), White);
            for (int i = 0; i < 3; i++)
            {
                c.Fill(Shape.Rotate(Shape.Segment(V(0.74f, 0.66f), V(0.74f, 0.80f), 0.014f), V(0.74f, 0.73f), i * 60f), White);
            }
        }

        public static void WorldDesert(HudCell c)
        {
            Badge(c, new Color(1f, 0.86f, 0.58f));
            c.Fill(Shape.Circle(V(0.70f, 0.68f), 0.09f), new Color(1f, 0.62f, 0.25f));
            c.Fill(InBadge(Shape.Box(V(0.5f, 0.14f), V(0.5f, 0.14f))), new Color(0.95f, 0.74f, 0.42f));
            Sdf pyramid = Shape.Polygon(V(0.18f, 0.26f), V(0.46f, 0.62f), V(0.74f, 0.26f));
            c.Fill(pyramid, new Color(0.92f, 0.68f, 0.36f));
            c.Fill(Shape.Polygon(V(0.46f, 0.62f), V(0.74f, 0.26f), V(0.52f, 0.26f)), new Color(0.80f, 0.55f, 0.28f));
        }

        public static void WorldVolcano(HudCell c)
        {
            Badge(c, new Color(0.80f, 0.70f, 0.98f));
            Sdf cone = Shape.Round(Shape.Polygon(V(0.16f, 0.18f), V(0.38f, 0.60f), V(0.62f, 0.60f), V(0.84f, 0.18f)), 0.02f);
            c.Fill(InBadge(cone), new Color(0.60f, 0.42f, 0.38f));
            c.Fill(Shape.Round(Shape.Polygon(V(0.38f, 0.60f), V(0.62f, 0.60f), V(0.58f, 0.48f), V(0.52f, 0.54f), V(0.47f, 0.44f),
                V(0.42f, 0.52f)), 0.015f), new Color(1f, 0.55f, 0.25f));
            c.Fill(Shape.Circle(V(0.42f, 0.72f), 0.06f), A(White, 0.85f));
            c.Fill(Shape.Circle(V(0.53f, 0.77f), 0.07f), A(White, 0.85f));
            c.Fill(Shape.Circle(V(0.63f, 0.71f), 0.05f), A(White, 0.85f));
        }

        // -----------------------------------------------------------------
        // Power-ups and signature moves
        // -----------------------------------------------------------------

        internal static Sdf Bolt(Vector2 centre, float scale) =>
            Shape.Round(Shape.Polygon(
                centre + V(0.04f, 0.36f) * scale, centre + V(-0.20f, -0.02f) * scale, centre + V(-0.02f, -0.02f) * scale,
                centre + V(-0.08f, -0.36f) * scale, centre + V(0.20f, 0.06f) * scale, centre + V(0.02f, 0.06f) * scale), 0.02f);

        public static void Zoomies(HudCell c)
        {
            c.Fill(Shape.Segment(V(0.14f, 0.62f), V(0.30f, 0.62f), 0.025f), A(Sky, 0.9f));
            c.Fill(Shape.Segment(V(0.10f, 0.46f), V(0.28f, 0.46f), 0.025f), A(Sky, 0.9f));
            c.Icon(Bolt(V(0.56f, 0.5f), 1.1f), Gold, Edge);
        }

        public static void Magnet(HudCell c)
        {
            Sdf horseshoe = Shape.Union(
                Shape.Arc(V(0.5f, 0.46f), 0.20f, 0.14f, 180f, 360f),
                Shape.Box(V(0.30f, 0.60f), V(0.07f, 0.14f)),
                Shape.Box(V(0.70f, 0.60f), V(0.07f, 0.14f)));
            c.Icon(horseshoe, Coral, Edge);
            c.Fill(Shape.Box(V(0.30f, 0.70f), V(0.07f, 0.05f)), new Color(0.85f, 0.88f, 0.92f));
            c.Fill(Shape.Box(V(0.70f, 0.70f), V(0.07f, 0.05f)), new Color(0.85f, 0.88f, 0.92f));
        }

        public static void Spring(HudCell c)
        {
            // A stacked coil: flattened rings, a cap on top.
            var coil = new Sdf[5];
            for (int i = 0; i < 4; i++)
            {
                Sdf ring = Shape.Ellipse(V(0.5f, 0.22f + i * 0.12f), V(0.22f, 0.065f));
                coil[i] = p => Mathf.Abs(ring(p)) - 0.025f;
            }

            coil[4] = Shape.Box(V(0.5f, 0.76f), V(0.24f, 0.05f), 0.03f);
            c.Icon(Shape.Union(coil), Mint, Edge);
        }

        public static void DoubleCoins(HudCell c)
        {
            c.Icon(Shape.Circle(V(0.38f, 0.42f), 0.24f), Gold, Edge);
            c.Fill(Paw(V(0.38f, 0.42f), 0.65f), GoldDark);
            c.Icon(Shape.Circle(V(0.62f, 0.58f), 0.24f), Gold, Edge);
            c.Fill(Shape.Circle(V(0.62f, 0.58f), 0.18f), GoldLight);
            c.Fill(Paw(V(0.62f, 0.58f), 0.65f), GoldDark);
        }

        public static void HappyBark(HudCell c)
        {
            c.Icon(Shape.Round(Shape.Star(C, 10, 0.40f, 0.28f), 0.02f), new Color(1f, 0.62f, 0.30f), Edge);
            c.Fill(Shape.Circle(C, 0.20f), White);
            c.Fill(Shape.Union(Shape.Segment(V(0.5f, 0.46f), V(0.5f, 0.60f), 0.04f), Shape.Circle(V(0.5f, 0.38f), 0.035f)), Edge);
        }

        public static void CatDash(HudCell c)
        {
            c.Fill(Shape.Segment(V(0.12f, 0.36f), V(0.32f, 0.36f), 0.025f), A(Lavender, 0.9f));
            c.Fill(Shape.Segment(V(0.08f, 0.64f), V(0.28f, 0.64f), 0.025f), A(Lavender, 0.9f));
            Sdf arrow = Shape.Union(Shape.Segment(V(0.30f, 0.5f), V(0.62f, 0.5f), 0.08f),
                Shape.Round(Shape.Polygon(V(0.56f, 0.74f), V(0.86f, 0.5f), V(0.56f, 0.26f)), 0.03f));
            c.Icon(arrow, Lavender, Edge);
        }

        public static void SuperHop(HudCell c)
        {
            Sdf chevrons = Shape.Union(
                Shape.Union(Shape.Segment(V(0.26f, 0.30f), V(0.5f, 0.52f), 0.06f), Shape.Segment(V(0.5f, 0.52f), V(0.74f, 0.30f), 0.06f)),
                Shape.Union(Shape.Segment(V(0.26f, 0.52f), V(0.5f, 0.74f), 0.06f), Shape.Segment(V(0.5f, 0.74f), V(0.74f, 0.52f), 0.06f)));
            c.Icon(chevrons, Mint, Edge);
        }

        public static void MiniZoomies(HudCell c)
        {
            c.Fill(Shape.Arc(C, 0.36f, 0.05f, 100f, 260f), A(Sky, 0.9f));
            c.Icon(Bolt(V(0.54f, 0.5f), 0.95f), Sky, Edge);
        }
    }
}
