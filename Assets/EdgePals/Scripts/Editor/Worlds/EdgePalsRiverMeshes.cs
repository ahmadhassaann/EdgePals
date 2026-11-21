using System.Collections.Generic;
using EdgePals.EditorTools.Visuals;
using EdgePals.Visuals;
using UnityEngine;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>
    /// Generated geometry for the Splashy River world (P06): the riverside path, the river
    /// beside it, the waterfall cliffs, the obstacle skins, the gateways and the waterfall
    /// curtain. Vertex-coloured like the meadow, so everything shares the toon materials.
    /// Every obstacle skin stays inside its validated collider.
    /// </summary>
    internal static class EdgePalsRiverMeshes
    {
        public const float SegmentLength = 30f;

        // Splashy River palette (sRGB): aqua, mint, sunshine highlights, warm wood.
        public static readonly Color PathSand = new Color(0.97f, 0.88f, 0.68f);
        public static readonly Color PathSandB = new Color(0.94f, 0.84f, 0.63f);
        public static readonly Color Plank = new Color(0.84f, 0.63f, 0.42f);
        public static readonly Color PlankDark = new Color(0.72f, 0.52f, 0.34f);
        public static readonly Color Stripe = new Color(1.00f, 0.97f, 0.90f);
        public static readonly Color Bank = new Color(0.62f, 0.86f, 0.55f);
        public static readonly Color Shore = new Color(0.90f, 0.84f, 0.68f);
        public static readonly Color Stone = new Color(0.80f, 0.79f, 0.90f);
        public static readonly Color StoneDark = new Color(0.66f, 0.66f, 0.80f);
        public static readonly Color Moss = new Color(0.50f, 0.80f, 0.45f);
        public static readonly Color MossLight = new Color(0.64f, 0.90f, 0.55f);
        public static readonly Color Wood = new Color(0.76f, 0.54f, 0.34f);
        public static readonly Color WoodDark = new Color(0.58f, 0.39f, 0.22f);
        public static readonly Color WoodEnd = new Color(0.95f, 0.80f, 0.58f);
        public static readonly Color Rope = new Color(1.00f, 0.94f, 0.80f);
        public static readonly Color Aqua = new Color(0.45f, 0.82f, 0.90f);
        public static readonly Color Sunshine = new Color(1.00f, 0.84f, 0.25f);
        public static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        public static readonly Color Mint = new Color(0.60f, 0.93f, 0.78f);
        public static readonly Color Pink = new Color(1.00f, 0.66f, 0.74f);
        public static readonly Color White = Color.white;
        public static readonly Color Ink = new Color(0.25f, 0.22f, 0.30f);

        private static Vector3 Pad => EdgePalsMeadowMeshes.CurvePadding;

        // -----------------------------------------------------------------
        // Segment ground and dressing
        // -----------------------------------------------------------------

        /// <summary>
        /// The riverside path: warm sand lanes with cream lane stripes, and a wooden boardwalk
        /// across all lanes between <paramref name="plankStart"/> and <paramref name="plankEnd"/>.
        /// </summary>
        public static Mesh Ground(int laneCount, float laneWidth, float shoulder, float plankStart, float plankEnd, string meshName)
        {
            var builder = new EdgePalsMeshBuilder();
            float trackHalf = laneCount * laneWidth * 0.5f;
            const float stripeHalf = 0.06f;

            var edges = new List<float> { -trackHalf - shoulder, -trackHalf };
            var fills = new List<int> { -1 };
            for (int lane = 0; lane < laneCount; lane++)
            {
                float laneEnd = -trackHalf + (lane + 1) * laneWidth;
                bool last = lane == laneCount - 1;
                edges.Add(last ? laneEnd : laneEnd - stripeHalf);
                fills.Add(lane);
                if (!last)
                {
                    edges.Add(laneEnd + stripeHalf);
                    fills.Add(-2);
                }
            }

            edges.Add(trackHalf + shoulder);
            fills.Add(-1);

            float z0 = 0f;
            int plankIndex = 0;
            while (z0 < SegmentLength - 0.001f)
            {
                bool planks = z0 >= plankStart - 0.001f && z0 < plankEnd - 0.001f;
                float step = planks ? 0.625f : 2.5f;
                float z1 = Mathf.Min(SegmentLength, z0 + step);

                for (int column = 0; column < fills.Count; column++)
                {
                    int fill = fills[column];
                    Color color;
                    if (fill == -2)
                    {
                        color = Stripe;
                    }
                    else if (planks)
                    {
                        color = plankIndex % 2 == 0 ? Plank : PlankDark;
                    }
                    else if (fill == -1)
                    {
                        color = Bank;
                    }
                    else
                    {
                        color = fill % 2 == 0 ? PathSand : PathSandB;
                    }

                    Color paint = EdgePalsMeshBuilder.Paint(color);
                    float x0 = edges[column];
                    float x1 = edges[column + 1];
                    int a = builder.AddVertex(new Vector3(x0, 0f, z0), Vector3.up, paint, new Vector2(x0, z0));
                    int b = builder.AddVertex(new Vector3(x1, 0f, z0), Vector3.up, paint, new Vector2(x1, z0));
                    int c = builder.AddVertex(new Vector3(x1, 0f, z1), Vector3.up, paint, new Vector2(x1, z1));
                    int d = builder.AddVertex(new Vector3(x0, 0f, z1), Vector3.up, paint, new Vector2(x0, z1));
                    builder.AddQuad(a, b, c, d);
                }

                if (planks)
                {
                    plankIndex++;
                }

                z0 = z1;
            }

            return builder.ToMesh(meshName, Pad);
        }

        /// <summary>
        /// Everything beside one river segment, as three meshes: solid (left verge, right bank and
        /// far bank, both rails, baked solid props), foliage (baked swaying props) and water.
        /// The rails are merged into the solid mesh, so a river segment costs four draws.
        /// </summary>
        public static void Dressing(int seed, PropSet props, string meshName, out Mesh solid, out Mesh foliage, out Mesh water)
        {
            const float edge = WorldGround.TrackEdge;
            var solidBuilder = new EdgePalsMeshBuilder();
            var foliageBuilder = new EdgePalsMeshBuilder();

            EdgePalsMeadowMeshes.AddVerge(solidBuilder, edge, -1f);
            AddRightBanks(solidBuilder);
            AddRopeFence(solidBuilder, -edge);
            AddLogRail(solidBuilder, edge);

            var placements = new List<PropInstance>(64);
            PropPlacer.Generate(props, PropPlacementMode.BakedIntoSegment, seed, edge, SegmentLength, placements);
            foreach (PropInstance placement in placements)
            {
                var filter = placement.Entry.prefab.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 m = Matrix4x4.TRS(placement.Position, Quaternion.Euler(0f, placement.Yaw, 0f), Vector3.one * placement.Scale);
                (placement.Entry.isFoliage ? foliageBuilder : solidBuilder).AppendColoredMesh(filter.sharedMesh, m);
            }

            solid = solidBuilder.ToMesh(meshName + "_Solid", Pad);
            foliage = foliageBuilder.ToMesh(meshName + "_Foliage", Pad);
            water = WaterStrip(WorldGround.RiverNearShore - 0.6f, WorldGround.RiverFarShore + 1.5f, 0f, SegmentLength,
                WorldGround.WaterLevel, meshName + "_Water");
        }

        /// <summary>
        /// A flat water surface for EdgePals/ToonWater, in rows so it bends with the curved world.
        /// Vertex alpha paints foam along both shores.
        /// </summary>
        public static Mesh WaterStrip(float x0, float x1, float z0, float z1, float y, string meshName)
        {
            var builder = new EdgePalsMeshBuilder();
            AddWater(builder, x0, x1, z0, z1, y);
            return builder.ToMesh(meshName, Pad);
        }

        private static void AddWater(EdgePalsMeshBuilder builder, float x0, float x1, float z0, float z1, float y)
        {
            float[] xs = { x0, x0 + 0.9f, x0 + 2.2f, (x0 + x1) * 0.5f, x1 - 2.2f, x1 - 0.9f, x1 };
            int rows = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 2.5f));
            int start = builder.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                float z = Mathf.Lerp(z0, z1, row / (float)rows);
                for (int c = 0; c < xs.Length; c++)
                {
                    // Foam (alpha) at the shores.
                    float foam = c == 0 || c == xs.Length - 1 ? 1f : c == 1 || c == xs.Length - 2 ? 0.45f : 0f;
                    Color color = Color.white;
                    color.a = foam;
                    builder.AddVertex(new Vector3(xs[c], y, z), Vector3.up, color, new Vector2(xs[c], z));
                }
            }

            int columns = xs.Length;
            for (int row = 0; row < rows; row++)
            {
                for (int c = 0; c < columns - 1; c++)
                {
                    int a = start + row * columns + c;
                    builder.AddQuad(a, a + 1, a + columns + 1, a + columns);
                }
            }
        }

        /// <summary>Right-hand side: a grassy bank by the fence, a sandy shore into the water, and the far bank.</summary>
        private static void AddRightBanks(EdgePalsMeshBuilder builder)
        {
            float[] near = { WorldGround.TrackEdge, WorldGround.RiverNearShore - 0.8f, WorldGround.RiverNearShore + 0.4f };
            Color[] nearColors = { Bank, Shore, Shore };
            AddHeightStrip(builder, near, nearColors, x => WorldGround.RiverRightHeight(x, 0f) - 0.02f);

            float far0 = WorldGround.RiverFarShore - 0.5f;
            float[] far = { far0, far0 + 2f, far0 + 5f, far0 + 10f, far0 + 18f, far0 + 30f };
            Color[] farColors = { Shore, Bank, Bank, MossLight, MossLight, MossLight };
            AddHeightStrip(builder, far, farColors, null);
        }

        private static void AddHeightStrip(EdgePalsMeshBuilder builder, float[] xs, Color[] colors, System.Func<float, float> flatHeight)
        {
            const float rowLength = 2.5f;
            int rows = Mathf.RoundToInt(SegmentLength / rowLength);
            int start = builder.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                float z = row * rowLength;
                for (int c = 0; c < xs.Length; c++)
                {
                    float x = xs[c];
                    float y = flatHeight != null ? flatHeight(x) : WorldGround.RiverRightHeight(x, z) - 0.02f;
                    float dx = WorldGround.RiverRightHeight(x + 0.5f, z) - WorldGround.RiverRightHeight(x - 0.5f, z);
                    float dz = WorldGround.RiverRightHeight(x, z + 0.5f) - WorldGround.RiverRightHeight(x, z - 0.5f);
                    var normal = new Vector3(-dx, 1f, -dz).normalized;
                    builder.AddVertex(new Vector3(x, y, z), normal, EdgePalsMeshBuilder.Paint(colors[c]), new Vector2(x, z));
                }
            }

            int columns = xs.Length;
            for (int row = 0; row < rows; row++)
            {
                for (int c = 0; c < columns - 1; c++)
                {
                    int a = start + row * columns + c;
                    builder.AddQuad(a, a + 1, a + columns + 1, a + columns);
                }
            }
        }

        /// <summary>Wooden posts with two cream ropes, along the left edge.</summary>
        private static void AddRopeFence(EdgePalsMeshBuilder builder, float x)
        {
            for (float z = 1.5f; z < SegmentLength; z += 3f)
            {
                builder.Cylinder(Matrix4x4.Translate(new Vector3(x, 0.32f, z)), 0.08f, 0.64f, 6, Wood);
                builder.Sphere(Matrix4x4.Translate(new Vector3(x, 0.66f, z)), Vector3.one * 0.09f, 6, 4, WoodEnd);
            }

            builder.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.55f, SegmentLength * 0.5f)), new Vector3(0.05f, 0.05f, SegmentLength), 0f, 0, Rope, 2.5f);
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.3f, SegmentLength * 0.5f)), new Vector3(0.05f, 0.05f, SegmentLength), 0f, 0, Rope, 2.5f);
        }

        /// <summary>A low log rail on stubby posts, along the river side.</summary>
        private static void AddLogRail(EdgePalsMeshBuilder builder, float x)
        {
            for (float z = 1.5f; z < SegmentLength; z += 3f)
            {
                builder.Cylinder(Matrix4x4.Translate(new Vector3(x, 0.22f, z)), 0.1f, 0.44f, 6, WoodDark);
            }

            Quaternion along = Quaternion.Euler(90f, 0f, 0f);
            for (int piece = 0; piece < 6; piece++)
            {
                float z = piece * 5f + 2.5f;
                builder.Cylinder(Matrix4x4.TRS(new Vector3(x, 0.42f, z), along, Vector3.one), 0.11f, 5.02f, 7, Wood, 0f, false);
            }
        }

        // -----------------------------------------------------------------
        // Obstacle skins (each fits its validated collider)
        // -----------------------------------------------------------------

        /// <summary>Jump: a floating log across the lane, with mossy patches. Collider 2.1 x 1.1 x 0.7.</summary>
        public static Mesh Log()
        {
            var b = new EdgePalsMeshBuilder();
            Quaternion across = Quaternion.Euler(0f, 0f, 90f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0.34f, 0f), across, Vector3.one), 0.32f, 1.9f, 14, Wood);
            b.Cylinder(Matrix4x4.TRS(new Vector3(-0.96f, 0.34f, 0f), across, Vector3.one), 0.27f, 0.04f, 14, WoodEnd);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0.96f, 0.34f, 0f), across, Vector3.one), 0.27f, 0.04f, 14, WoodEnd);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.35f, 0.62f, 0f)), new Vector3(0.3f, 0.09f, 0.22f), 8, 4, Moss);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.45f, 0.6f, 0.05f)), new Vector3(0.22f, 0.08f, 0.18f), 8, 4, MossLight);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0.15f, 0.72f, 0f), Quaternion.Euler(0f, 0f, -25f), Vector3.one), 0.05f, 0.3f, 6, WoodDark);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.21f, 0.88f, 0f)), new Vector3(0.1f, 0.05f, 0.07f), 6, 4, MossLight);
            return b.ToMesh("Obstacle_Log", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Slide: two mossy stone posts, a log beam and a curtain of hanging vines. Clear below 1.05m.</summary>
        public static Mesh VineArch()
        {
            var b = new EdgePalsMeshBuilder();
            b.RoundedBox(Matrix4x4.Translate(new Vector3(-1.05f, 1.15f, 0f)), new Vector3(0.36f, 2.3f, 0.42f), 0.14f, 1, Stone, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(1.05f, 1.15f, 0f)), new Vector3(0.36f, 2.3f, 0.42f), 0.14f, 1, Stone, 10f);
            b.Sphere(Matrix4x4.Translate(new Vector3(-1.05f, 2.32f, 0f)), new Vector3(0.26f, 0.1f, 0.26f), 8, 4, Moss);
            b.Sphere(Matrix4x4.Translate(new Vector3(1.05f, 2.32f, 0f)), new Vector3(0.26f, 0.1f, 0.26f), 8, 4, Moss);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 2.28f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one), 0.22f, 2.6f, 12, Wood);

            // Vines: from the beam down to just above the 1.05m clearance, with leaves.
            for (int i = 0; i < 9; i++)
            {
                float x = -0.84f + i * 0.21f;
                float bottom = 1.15f + (i % 3) * 0.12f;
                float length = 2.12f - bottom;
                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, bottom + length * 0.5f, -0.02f)), new Vector3(0.05f, length, 0.05f), 0f, 0, Moss, 10f);
                for (float y = bottom + 0.12f; y < 2.05f; y += 0.28f)
                {
                    float side = ((int)(y * 10f) + i) % 2 == 0 ? -1f : 1f;
                    b.Sphere(Matrix4x4.Translate(new Vector3(x + side * 0.06f, y, -0.05f)), new Vector3(0.08f, 0.05f, 0.03f), 5, 3,
                        i % 2 == 0 ? MossLight : Moss);
                }

                if (i % 3 == 1)
                {
                    b.Sphere(Matrix4x4.Translate(new Vector3(x, bottom + 0.05f, -0.07f)), Vector3.one * 0.07f, 6, 4, Pink);
                }
            }

            return b.ToMesh("Obstacle_VineArch", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Change lane: a big rounded river stone with a moss cap and pebbles. Fits the 1.8m cube.</summary>
        public static Mesh MossyRock()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.78f, 0f)), new Vector3(0.86f, 0.78f, 0.82f), 14, 9, Stone);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.45f, 0.42f, -0.35f)), new Vector3(0.42f, 0.38f, 0.4f), 10, 6, StoneDark);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.5f, 0.35f, 0.3f)), new Vector3(0.36f, 0.32f, 0.34f), 10, 6, StoneDark);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 1.42f, 0f)), new Vector3(0.62f, 0.2f, 0.58f), 12, 6, Moss);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.18f, 1.56f, -0.1f)), new Vector3(0.3f, 0.12f, 0.28f), 10, 5, MossLight);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.25f, 1.6f, 0.15f)), Vector3.one * 0.08f, 6, 4, Sunshine);
            return b.ToMesh("Obstacle_MossyRock", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Timing: a wooden barrel lying on its side (long axis Z) so it rolls as it drifts. Centred on its origin.</summary>
        public static Mesh Barrel()
        {
            var b = new EdgePalsMeshBuilder();
            Quaternion along = Quaternion.Euler(90f, 0f, 0f);
            b.Cylinder(Matrix4x4.TRS(Vector3.zero, along, Vector3.one), 0.58f, 1.0f, 16, Wood);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, -0.28f), along, Vector3.one), 0.61f, 0.1f, 16, Sunshine, 0f, false);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, 0.28f), along, Vector3.one), 0.61f, 0.1f, 16, Sunshine, 0f, false);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, -0.51f), along, Vector3.one), 0.5f, 0.03f, 16, WoodEnd);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, 0.51f), along, Vector3.one), 0.5f, 0.03f, 16, WoodEnd);

            // Staves: darker lines on the curved side, so the roll is visible.
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                Quaternion turn = Quaternion.Euler(0f, 0f, angle);
                b.RoundedBox(Matrix4x4.TRS(turn * new Vector3(0.585f, 0f, 0f), turn, Vector3.one), new Vector3(0.02f, 0.06f, 0.96f), 0f, 0, WoodDark, 10f);
            }

            return b.ToMesh("Obstacle_Barrel", new Vector3(0.5f, 20f, 0.5f));
        }

        // -----------------------------------------------------------------
        // Generated props (ducks, frogs, reeds, jetty)
        // -----------------------------------------------------------------

        /// <summary>A round rubber-duck-style duck floating on the water. Sway weight makes it bob in the foliage shader.</summary>
        public static Mesh Duck()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.16f, 0f)), new Vector3(0.24f, 0.18f, 0.3f), 10, 6, Sunshine, 0.25f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.38f, 0.16f)), Vector3.one * 0.14f, 10, 6, Sunshine, 0.35f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.36f, 0.31f)), new Vector3(0.07f, 0.035f, 0.07f), 6, 4, Coral, 0.35f);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.07f, 0.42f, 0.27f)), Vector3.one * 0.025f, 5, 3, Ink, 0.35f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.07f, 0.42f, 0.27f)), Vector3.one * 0.025f, 5, 3, Ink, 0.35f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.22f, -0.28f)), new Vector3(0.08f, 0.08f, 0.06f), 6, 4, Sunshine, 0.3f);
            return b.ToMesh("Prop_Duck", Pad);
        }

        /// <summary>A small smiling frog sitting on a lily pad.</summary>
        public static Mesh Frog()
        {
            var b = new EdgePalsMeshBuilder();
            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 0.01f, 0f)), 0.38f, 0.02f, 14, Moss, 0.1f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.15f, 0f)), new Vector3(0.18f, 0.13f, 0.16f), 10, 6, Mint, 0.2f);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.08f, 0.27f, 0.06f)), Vector3.one * 0.06f, 6, 4, Mint, 0.25f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.08f, 0.27f, 0.06f)), Vector3.one * 0.06f, 6, 4, Mint, 0.25f);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.08f, 0.29f, 0.1f)), Vector3.one * 0.028f, 5, 3, Ink, 0.25f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.08f, 0.29f, 0.1f)), Vector3.one * 0.028f, 5, 3, Ink, 0.25f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.16f, 0.15f)), new Vector3(0.07f, 0.02f, 0.02f), 6, 3, Coral, 0.2f);
            return b.ToMesh("Prop_Frog", Pad);
        }

        /// <summary>A clump of cattail reeds at the water's edge.</summary>
        public static Mesh Reeds(int seed)
        {
            var b = new EdgePalsMeshBuilder();
            var random = new System.Random(seed);
            for (int i = 0; i < 5; i++)
            {
                float x = (float)(random.NextDouble() - 0.5) * 0.5f;
                float z = (float)(random.NextDouble() - 0.5) * 0.5f;
                float height = 0.8f + (float)random.NextDouble() * 0.5f;
                b.Cylinder(Matrix4x4.Translate(new Vector3(x, height * 0.5f, z)), 0.02f, height, 5, Moss, 0f, false);
                if (i % 2 == 0)
                {
                    b.Capsule(Matrix4x4.Translate(new Vector3(x, height - 0.05f, z)), 0.045f, 0.22f, 5, 2, WoodDark, 1f);
                }
                else
                {
                    b.RoundedBox(Matrix4x4.TRS(new Vector3(x, height * 0.55f, z), Quaternion.Euler(0f, i * 40f, 8f), Vector3.one),
                        new Vector3(0.05f, height * 0.9f, 0.01f), 0f, 0, MossLight, 10f, 0.8f);
                }
            }

            return b.ToMesh("Prop_Reeds", Pad);
        }

        /// <summary>
        /// A short wooden jetty from the bank into the water (runtime hero prop on the river side).
        /// Built along -Z: PropPlacer turns right-side props by -90 degrees, which points -Z at the river.
        /// </summary>
        public static Mesh Jetty()
        {
            var b = new EdgePalsMeshBuilder();
            const float length = 4.2f;
            for (int i = 0; i < 7; i++)
            {
                float z = -(0.3f + i * 0.6f);
                b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.12f, z)), new Vector3(1.6f, 0.08f, 0.55f), 0.02f, 1, i % 2 == 0 ? Plank : PlankDark, 10f);
            }

            for (int i = 0; i < 3; i++)
            {
                float z = -(0.6f + i * (length - 0.9f) / 2f);
                b.Cylinder(Matrix4x4.Translate(new Vector3(-0.75f, -0.3f, z)), 0.08f, 1.0f, 6, WoodDark);
                b.Cylinder(Matrix4x4.Translate(new Vector3(0.75f, -0.3f, z)), 0.08f, 1.0f, 6, WoodDark);
            }

            b.Cylinder(Matrix4x4.Translate(new Vector3(0.75f, 0.45f, -(length - 0.2f))), 0.07f, 0.7f, 6, Wood);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.75f, 0.82f, -(length - 0.2f))), Vector3.one * 0.09f, 6, 4, Coral);
            return b.ToMesh("Prop_Jetty", Pad);
        }

        // -----------------------------------------------------------------
        // Backdrop: cliffs and waterfalls (repeats every period along z)
        // -----------------------------------------------------------------

        /// <summary>
        /// Distant river scenery from <paramref name="zStart"/> to <paramref name="zEnd"/>: forested
        /// hills on the left; on the right, stepped cliffs behind the river with grassy tops.
        /// Repeats every <paramref name="period"/> metres so the backdrop follower can wrap it.
        /// </summary>
        public static Mesh Cliffs(float period, float zStart, float zEnd, out List<Vector3> fallBases)
        {
            var b = new EdgePalsMeshBuilder();
            fallBases = new List<Vector3>();

            // Left: soft teal-green hills, like the meadow's but cooler.
            AddHillSide(b, period, zStart, zEnd, -1f, new Color(0.50f, 0.80f, 0.62f), new Color(0.66f, 0.86f, 0.80f));

            // Right: cliff blocks along the far bank, a waterfall in each notch.
            int copies = Mathf.CeilToInt((zEnd - zStart) / period);
            for (int copy = 0; copy < copies; copy++)
            {
                float zBase = zStart + copy * period;
                for (int block = 0; block < 6; block++)
                {
                    float z = zBase + block * (period / 6f) + 10f;
                    float height = 13f + Mathf.Sin(block * 1.7f) * 4f + (block % 2) * 3f;
                    float depth = 16f + (block % 3) * 3f;
                    var centre = new Vector3(40f + depth * 0.5f, height * 0.5f - 1f, z);
                    // Distant and fogged: one rounding step and long faces keep each block to a few hundred triangles.
                    b.RoundedBox(Matrix4x4.Translate(centre), new Vector3(depth, height, period / 6f + 1.5f), 2.2f, 1, Stone, 30f);
                    b.RoundedBox(Matrix4x4.Translate(new Vector3(centre.x, height - 0.5f, z)), new Vector3(depth + 0.6f, 1.2f, period / 6f + 2f), 0f, 0, Moss, 30f);
                    b.Sphere(Matrix4x4.Translate(new Vector3(centre.x - depth * 0.3f, height + 0.5f, z - 2f)), new Vector3(3f, 2.2f, 3f), 6, 3, MossLight);

                    // Waterfalls on alternate blocks: the base is where foam bubbles up.
                    if (block % 3 == 1)
                    {
                        fallBases.Add(new Vector3(40f - 0.6f, WorldGround.WaterLevel + 0.3f, z));
                    }
                }
            }

            return b.ToMesh("River_Cliffs", new Vector3(5f, 60f, 5f));
        }

        /// <summary>Waterfall sheets down the cliff faces at each base, for ToonWater with mesh UVs (v runs downwards).</summary>
        public static Mesh Falls(List<Vector3> bases)
        {
            var b = new EdgePalsMeshBuilder();
            foreach (Vector3 basePoint in bases)
            {
                const float width = 5f;
                const float height = 13f;
                const int rows = 6;
                int start = b.VertexCount;
                for (int row = 0; row <= rows; row++)
                {
                    float v = row / (float)rows;
                    float y = basePoint.y + height * (1f - v);

                    // A gentle outward bulge at the top, like water leaving the lip.
                    float x = basePoint.x - Mathf.Sin(v * Mathf.PI) * 0.8f;
                    for (int c = 0; c <= 2; c++)
                    {
                        float u = c / 2f;
                        float z = basePoint.z + (u - 0.5f) * width;
                        Color color = Color.white;
                        color.a = row == rows ? 1f : (c == 1 ? 0f : 0.5f);
                        b.AddVertex(new Vector3(x, y, z), Vector3.left, color, new Vector2(u, v));
                    }
                }

                for (int row = 0; row < rows; row++)
                {
                    for (int c = 0; c < 2; c++)
                    {
                        int a = start + row * 3 + c;
                        b.AddQuad(a, a + 1, a + 4, a + 3);
                    }
                }

                // A foamy plunge pool in front of the fall.
                AddWater(b, basePoint.x - 4f, basePoint.x + 0.5f, basePoint.z - 4f, basePoint.z + 4f, WorldGround.WaterLevel + 0.02f);
            }

            return b.ToMesh("River_Falls", new Vector3(5f, 60f, 5f));
        }

        /// <summary>A point cloud at the fall bases: the foam particle system emits from its vertices.</summary>
        public static Mesh EmitterPoints(List<Vector3> points, string meshName)
        {
            // A particle Shape module needs a triangle mesh (a point cloud is rejected as invalid),
            // so each base gets a tiny upright triangle; the system emits from its vertices.
            var mesh = new Mesh { name = meshName };
            var vertices = new List<Vector3>(points.Count * 3);
            var triangles = new List<int>(points.Count * 3);
            foreach (Vector3 p in points)
            {
                int start = vertices.Count;
                vertices.Add(p + new Vector3(0f, 0f, -0.8f));
                vertices.Add(p + new Vector3(0f, 0.4f, 0f));
                vertices.Add(p + new Vector3(0f, 0f, 0.8f));
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddHillSide(EdgePalsMeshBuilder b, float period, float zStart, float zEnd, float side, Color near, Color far)
        {
            float[] xs = { 30f, 42f, 55f, 70f, 90f, 115f };
            const float rowLength = 5f;
            int rows = Mathf.CeilToInt((zEnd - zStart) / rowLength);
            int start = b.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                float z = zStart + row * rowLength;
                for (int c = 0; c < xs.Length; c++)
                {
                    float phase = (z / period) * Mathf.PI * 2f;
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 60f, xs[c]));
                    float y = 1f + rise * (8f + (Mathf.Sin(phase * 3f + xs[c] * 0.07f) * 0.5f + 0.5f) * 10f);
                    Color color = Color.Lerp(near, far, c / (float)(xs.Length - 1));
                    b.AddVertex(new Vector3(xs[c] * side, y, z), Vector3.up, EdgePalsMeshBuilder.Paint(color), new Vector2(xs[c], z));
                }
            }

            for (int row = 0; row < rows; row++)
            {
                for (int c = 0; c < xs.Length - 1; c++)
                {
                    int a = start + row * xs.Length + c;
                    b.AddQuad(a, a + 1, a + xs.Length + 1, a + xs.Length);
                }
            }
        }

        // -----------------------------------------------------------------
        // Gateways
        // -----------------------------------------------------------------

        /// <summary>
        /// Bridge into the river: a plank deck across all lanes over wide water, rope railings, and
        /// a big log arch at mid-span with a round sign. Returns the solid mesh; water is separate.
        /// </summary>
        public static Mesh BridgeDeck(out Mesh water)
        {
            var b = new EdgePalsMeshBuilder();
            const float half = 5.1f;

            // Deck planks across the track, with darker every other plank.
            for (float z = 0f; z < SegmentLength - 0.01f; z += 0.75f)
            {
                Color color = Mathf.RoundToInt(z / 0.75f) % 2 == 0 ? Plank : PlankDark;
                b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, -0.06f, z + 0.375f)), new Vector3(half * 2f, 0.12f, 0.72f), 0f, 0, color, 12f);
            }

            // Cream lane stripes on the planks keep the lanes readable.
            foreach (float x in new[] { -1.25f, 1.25f })
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.005f, SegmentLength * 0.5f)), new Vector3(0.12f, 0.01f, SegmentLength), 0f, 0, Stripe, 2.5f);
            }

            // Railings: posts and two ropes per side; pilings into the water.
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half - 0.15f);
                for (float z = 1.5f; z < SegmentLength; z += 3f)
                {
                    b.Cylinder(Matrix4x4.Translate(new Vector3(x, 0.4f, z)), 0.1f, 0.8f, 6, Wood);
                    b.Sphere(Matrix4x4.Translate(new Vector3(x, 0.84f, z)), Vector3.one * 0.11f, 6, 4, WoodEnd);
                    b.Cylinder(Matrix4x4.Translate(new Vector3(x, -0.6f, z)), 0.14f, 1.2f, 6, WoodDark);
                }

                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.7f, SegmentLength * 0.5f)), new Vector3(0.06f, 0.06f, SegmentLength), 0f, 0, Rope, 2.5f);
                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.4f, SegmentLength * 0.5f)), new Vector3(0.06f, 0.06f, SegmentLength), 0f, 0, Rope, 2.5f);
            }

            AddArch(b, SegmentLength * 0.5f, Wood, WoodEnd, Moss);
            AddSign(b, SegmentLength * 0.5f, Aqua);
            AddWaterDropIcon(b, new Vector3(0f, 6.75f, SegmentLength * 0.5f - 0.32f));

            var waterBuilder = new EdgePalsMeshBuilder();
            AddWater(waterBuilder, half - 0.2f, 34f, 0f, SegmentLength, WorldGround.WaterLevel);
            AddWater(waterBuilder, -34f, -half + 0.2f, 0f, SegmentLength, WorldGround.WaterLevel);
            water = waterBuilder.ToMesh("Gateway_Bridge_Water", Pad);
            return b.ToMesh("Gateway_Bridge", Pad);
        }

        /// <summary>
        /// Back into the meadow: two round hedge pillars covered in flowers, a flowery arc and a
        /// round sign with a flower. The ground and verges are the meadow's.
        /// </summary>
        public static Mesh FlowerGate()
        {
            var b = new EdgePalsMeshBuilder();
            float z = SegmentLength * 0.5f;
            Color hedge = new Color(0.46f, 0.78f, 0.42f);
            Color[] petals = { Coral, Sunshine, Pink, White, new Color(0.78f, 0.70f, 0.95f) };

            foreach (float side in new[] { -1f, 1f })
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 5.5f, 2.6f, z)), new Vector3(1.2f, 5.2f, 1.2f), 0.5f, 2, hedge, 10f);
                for (int i = 0; i < 6; i++)
                {
                    float y = 0.7f + i * 0.8f;
                    Vector3 p = new Vector3(side * (5.5f - 0.62f), y, z + ((i % 2) - 0.5f) * 0.5f);
                    b.Sphere(Matrix4x4.Translate(p), new Vector3(0.05f, 0.18f, 0.18f), 6, 3, petals[i % petals.Length]);
                }
            }

            // The arc: hedge balls over the track.
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.Lerp(Mathf.PI, 0f, i / 10f);
                var p = new Vector3(Mathf.Cos(a) * 5.5f, 5.2f + Mathf.Sin(a) * 1.5f, z);
                b.Sphere(Matrix4x4.Translate(p), Vector3.one * 0.7f, 8, 5, hedge);
                b.Sphere(Matrix4x4.Translate(p + new Vector3(0f, 0.25f, -0.62f)), new Vector3(0.2f, 0.2f, 0.06f), 6, 3, petals[i % petals.Length]);
            }

            AddSign(b, z, Sunshine);
            AddFlowerIcon(b, new Vector3(0f, 6.75f, z - 0.32f));
            return b.ToMesh("Gateway_FlowerGate", Pad);
        }

        /// <summary>A log arch over all lanes: two posts and a curved top. Clear height 5m, well above any jump.</summary>
        private static void AddArch(EdgePalsMeshBuilder b, float z, Color wood, Color end, Color moss)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                b.Cylinder(Matrix4x4.Translate(new Vector3(side * 5.4f, 2.6f, z)), 0.32f, 5.2f, 10, wood);
                b.Sphere(Matrix4x4.Translate(new Vector3(side * 5.4f, 0.3f, z)), new Vector3(0.55f, 0.3f, 0.55f), 8, 4, moss);
            }

            Vector3 previous = new Vector3(-5.4f, 5.1f, z);
            for (int i = 1; i <= 10; i++)
            {
                float a = Mathf.Lerp(Mathf.PI, 0f, i / 10f);
                var p = new Vector3(Mathf.Cos(a) * 5.4f, 5.1f + Mathf.Sin(a) * 1.2f, z);
                Vector3 d = p - previous;
                b.Cylinder(Matrix4x4.TRS((p + previous) * 0.5f, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one),
                    0.28f, d.magnitude + 0.2f, 10, wood, 0f, false);
                previous = p;
            }

            b.Sphere(Matrix4x4.Translate(new Vector3(-2.6f, 6.0f, z - 0.2f)), new Vector3(0.5f, 0.18f, 0.35f), 8, 4, moss);
            b.Sphere(Matrix4x4.Translate(new Vector3(2.9f, 5.9f, z - 0.2f)), new Vector3(0.4f, 0.15f, 0.3f), 8, 4, moss);
            b.Cylinder(Matrix4x4.TRS(new Vector3(-5.4f, 5.25f, z), Quaternion.identity, Vector3.one), 0.3f, 0.05f, 10, end);
        }

        /// <summary>A big round sign at the top of the arch: white face, coloured rim, facing the racers.</summary>
        private static void AddSign(EdgePalsMeshBuilder b, float z, Color rim)
        {
            Quaternion facing = Quaternion.Euler(90f, 0f, 0f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 6.75f, z - 0.05f), facing, Vector3.one), 1.25f, 0.3f, 24, rim);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 6.75f, z - 0.21f), facing, Vector3.one), 1.05f, 0.04f, 24, White);
        }

        /// <summary>The river's icon: a fat water drop over a little wave.</summary>
        private static void AddWaterDropIcon(EdgePalsMeshBuilder b, Vector3 centre)
        {
            b.Sphere(Matrix4x4.Translate(centre + new Vector3(0f, -0.12f, 0f)), new Vector3(0.42f, 0.42f, 0.14f), 14, 8, Aqua);
            b.Cylinder(Matrix4x4.TRS(centre + new Vector3(0f, 0.32f, 0f), Quaternion.identity, Vector3.one), 0.36f, 0.5f, 12, Aqua, 0f, true, 0.02f);
            b.Sphere(Matrix4x4.Translate(centre + new Vector3(-0.14f, -0.02f, -0.12f)), new Vector3(0.09f, 0.13f, 0.03f), 6, 4, White);
            for (int i = 0; i < 3; i++)
            {
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(-0.5f + i * 0.5f, -0.72f + (i % 2) * 0.06f, 0f)),
                    new Vector3(0.26f, 0.08f, 0.06f), 8, 4, new Color(0.30f, 0.66f, 0.85f));
            }
        }

        /// <summary>The meadow's icon: a five-petal flower.</summary>
        private static void AddFlowerIcon(EdgePalsMeshBuilder b, Vector3 centre)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f + Mathf.PI * 0.5f;
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.42f),
                    new Vector3(0.28f, 0.28f, 0.08f), 10, 6, Coral);
            }

            b.Sphere(Matrix4x4.Translate(centre + new Vector3(0f, 0f, -0.06f)), new Vector3(0.24f, 0.24f, 0.1f), 10, 6, Sunshine);
            b.RoundedBox(Matrix4x4.Translate(centre + new Vector3(0f, -0.72f, 0.04f)), new Vector3(0.08f, 0.5f, 0.05f), 0f, 0, Moss, 10f);
        }

        // -----------------------------------------------------------------
        // Signature moment: behind the waterfall
        // -----------------------------------------------------------------

        /// <summary>
        /// A rock overhang over the track for about 18m: a wall of stacked mossy boulders on the
        /// left and a sandstone roof 8.5m up (far above any jump), so the waterfall curtain on the
        /// river side falls past the racers. Visual only.
        /// </summary>
        public static Mesh Overhang(float z0, float z1)
        {
            var b = new EdgePalsMeshBuilder();
            float zc = (z0 + z1) * 0.5f;
            float length = z1 - z0;
            // Near-white: a downward face only ever gets the shadow tint, which darkens it a lot.
            Color sandstone = new Color(1.00f, 0.98f, 0.93f);
            Color sandstoneDark = new Color(1.00f, 0.92f, 0.80f);

            // The wall: three courses of rounded boulders, each course set back a little.
            var random = new System.Random(4242);
            for (int course = 0; course < 3; course++)
            {
                float y = 1.2f + course * 2.6f;
                float x = -6.4f - course * 0.7f;
                for (float z = z0 - 1f; z < z1 + 1f; z += 2.4f)
                {
                    float w = 2.6f + (float)random.NextDouble() * 0.8f;
                    float h = 2.6f + (float)random.NextDouble() * 0.6f;
                    Color c = (course + (int)(z * 0.5f)) % 3 == 0 ? StoneDark : Stone;
                    b.RoundedBox(Matrix4x4.Translate(new Vector3(x - 0.6f, y, z + (float)random.NextDouble() * 0.4f)),
                        new Vector3(w, h, 2.6f), 0.9f, 2, c, 3f);
                    if (random.NextDouble() < 0.5)
                    {
                        b.Sphere(Matrix4x4.Translate(new Vector3(x + 0.55f, y + h * 0.45f, z)), new Vector3(0.5f, 0.18f, 0.7f), 8, 4, Moss);
                    }

                    if (random.NextDouble() < 0.3)
                    {
                        b.Sphere(Matrix4x4.Translate(new Vector3(x + 0.7f, y + h * 0.5f, z + 0.3f)), Vector3.one * 0.12f, 6, 4,
                            random.NextDouble() < 0.5 ? Pink : Sunshine);
                    }
                }
            }

            // The roof: pale sandstone (its underside is only ever lit by the sky), a mossy top,
            // and moss fringes hanging from both edges - still more than 7m above the lanes.
            b.RoundedBox(Matrix4x4.Translate(new Vector3(-0.8f, 8.9f, zc)), new Vector3(15f, 0.9f, length), 0.4f, 2, sandstone, 3f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(-0.8f, 9.45f, zc)), new Vector3(15.4f, 0.4f, length + 0.4f), 0.2f, 2, Moss, 3f);
            for (float z = z0 + 0.6f; z < z1; z += 0.9f)
            {
                float drop = 0.5f + Mathf.Abs(Mathf.Sin(z * 1.7f)) * 0.7f;
                b.RoundedBox(Matrix4x4.Translate(new Vector3(6.55f, 8.45f - drop * 0.5f, z)), new Vector3(0.12f, drop, 0.35f), 0f, 0, Moss, 10f);
                b.Sphere(Matrix4x4.Translate(new Vector3(6.55f, 8.45f - drop, z)), new Vector3(0.12f, 0.08f, 0.2f), 5, 3, MossLight);
            }

            // The underside: a toon surface facing down never sees the sun and reads as a dark
            // ceiling. A stylised cheat: a down-facing sheet with upward normals, lit like the
            // ground, in soft sandstone strata.
            for (int band = 0; band < 6; band++)
            {
                float bz0 = Mathf.Lerp(z0, z1, band / 6f);
                float bz1 = Mathf.Lerp(z0, z1, (band + 1) / 6f);
                Color paint = EdgePalsMeshBuilder.Paint(band % 2 == 0 ? sandstone : sandstoneDark);
                int v0 = b.AddVertex(new Vector3(-8.2f, 8.44f, bz0), Vector3.up, paint, Vector2.zero);
                int v1 = b.AddVertex(new Vector3(6.6f, 8.44f, bz0), Vector3.up, paint, Vector2.zero);
                int v2 = b.AddVertex(new Vector3(6.6f, 8.44f, bz1), Vector3.up, paint, Vector2.zero);
                int v3 = b.AddVertex(new Vector3(-8.2f, 8.44f, bz1), Vector3.up, paint, Vector2.zero);
                b.AddTriangleRaw(v0, v1, v2);
                b.AddTriangleRaw(v0, v2, v3);
            }

            for (float x = -6f; x < 6f; x += 1.6f)
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 8.3f, z0 + 0.3f)), new Vector3(1.4f, 0.5f, 0.5f), 0.2f, 1, sandstoneDark, 10f);
                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 8.3f, z1 - 0.3f)), new Vector3(1.4f, 0.5f, 0.5f), 0.2f, 1, sandstoneDark, 10f);
            }

            return b.ToMesh("River_Overhang", Pad);
        }

        /// <summary>
        /// The waterfall curtain beside the lanes: many thin vertical streaks for EdgePals/Ribbon
        /// (uv.x runs down the fall, uv.y across each streak), each with its own phase so the
        /// dashes read as water falling rather than a pattern. From the roof edge to the water.
        /// </summary>
        public static Mesh Curtain(float x, float z0, float z1, float top)
        {
            var b = new EdgePalsMeshBuilder();
            const float streakWidth = 0.32f;
            const float spacing = 0.26f;
            int streaks = Mathf.CeilToInt((z1 - z0) / spacing);
            float bottom = WorldGround.WaterLevel;
            var random = new System.Random(77);
            for (int i = 0; i < streaks; i++)
            {
                float zc = z0 + (i + 0.5f) * spacing;
                float xi = x + (float)(random.NextDouble() - 0.5) * 0.3f;
                float phase = (float)random.NextDouble();
                float stretch = 0.8f + (float)random.NextDouble() * 0.5f;
                Color tint = random.NextDouble() < 0.5 ? new Color(0.92f, 0.99f, 1f, 0.6f) : new Color(0.62f, 0.88f, 0.96f, 0.5f);
                const int rows = 6;
                int start = b.VertexCount;
                for (int row = 0; row <= rows; row++)
                {
                    float v = row / (float)rows;
                    float y = Mathf.Lerp(top, bottom, v);
                    float u = v * stretch + phase;
                    b.AddVertex(new Vector3(xi, y, zc - streakWidth * 0.5f), Vector3.left, tint, new Vector2(u, 0f));
                    b.AddVertex(new Vector3(xi, y, zc + streakWidth * 0.5f), Vector3.left, tint, new Vector2(u, 1f));
                }

                for (int row = 0; row < rows; row++)
                {
                    int a = start + row * 2;
                    b.AddTriangleRaw(a, a + 1, a + 3);
                    b.AddTriangleRaw(a, a + 3, a + 2);
                }
            }

            return b.ToMesh("River_Curtain", Pad);
        }
    }
}
