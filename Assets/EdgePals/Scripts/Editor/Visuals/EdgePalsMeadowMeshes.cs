using System.Collections.Generic;
using EdgePals.Visuals;
using UnityEngine;

namespace EdgePals.EditorTools.Visuals
{
    /// <summary>
    /// Recipes for every generated Sunny Meadow mesh. All vertex-coloured, all rounded, all
    /// sized in metres. Randomness is seeded so a regenerated meadow is identical.
    ///
    /// Visual only: nothing here touches a collider, so the track validator's guarantees hold.
    /// </summary>
    internal static class EdgePalsMeadowMeshes
    {
        public const float SegmentLength = 30f;

        // Sunny Toybox palette (sRGB).
        public static readonly Color GrassA = new Color(0.55f, 0.83f, 0.42f);
        public static readonly Color GrassB = new Color(0.63f, 0.88f, 0.48f);
        public static readonly Color LaneStripe = new Color(0.98f, 0.97f, 0.86f);
        public static readonly Color Shoulder = new Color(0.99f, 0.88f, 0.64f);
        public static readonly Color VergeNear = new Color(0.47f, 0.79f, 0.42f);
        public static readonly Color VergeFar = new Color(0.68f, 0.89f, 0.55f);
        public static readonly Color Cream = new Color(1.00f, 0.97f, 0.91f);
        public static readonly Color Trunk = new Color(0.72f, 0.51f, 0.33f);
        public static readonly Color Rock = new Color(0.82f, 0.80f, 0.90f);
        public static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        public static readonly Color Sunshine = new Color(1.00f, 0.84f, 0.25f);
        public static readonly Color Mint = new Color(0.60f, 0.93f, 0.78f);
        public static readonly Color Lavender = new Color(0.78f, 0.70f, 0.95f);
        public static readonly Color SkyBlue = new Color(0.53f, 0.81f, 0.92f);
        public static readonly Color Caramel = new Color(0.76f, 0.56f, 0.34f);
        public static readonly Color CaramelDark = new Color(0.58f, 0.39f, 0.22f);
        public static readonly Color Pink = new Color(1.00f, 0.66f, 0.74f);
        public static readonly Color White = new Color(1f, 1f, 1f);

        private static readonly Color[] LeafColors =
        {
            new Color(0.45f, 0.80f, 0.45f),
            new Color(0.56f, 0.86f, 0.50f),
            new Color(0.40f, 0.74f, 0.50f)
        };

        private static readonly Color[] BlossomColors =
        {
            new Color(1.00f, 0.74f, 0.80f),
            new Color(1.00f, 0.80f, 0.86f)
        };

        private static readonly Color[] FlowerColors = { Coral, Sunshine, Lavender, White, Pink };

        /// <summary>Padding that covers the curved-world bend over the visible distance.</summary>
        public static readonly Vector3 CurvePadding = new Vector3(2f, 40f, 2f);

        // -----------------------------------------------------------------
        // Track surface
        // -----------------------------------------------------------------

        /// <summary>
        /// The running surface: lanes in two alternating greens, soft cream lines between lanes,
        /// sandy shoulders, and a gentle mowed checker every 5m so speed reads clearly.
        /// Top face only, at y = 0, from z = 0 to <see cref="SegmentLength"/>.
        /// </summary>
        public static Mesh Ground(int laneCount, float laneWidth, float shoulder)
        {
            var builder = new EdgePalsMeshBuilder();
            float trackHalf = laneCount * laneWidth * 0.5f;
            const float stripeHalf = 0.06f;
            const float rowLength = 2.5f;

            // Column edges: shoulder, then each lane split by thin stripes at the lane boundaries.
            var edges = new System.Collections.Generic.List<float> { -trackHalf - shoulder, -trackHalf };
            var fills = new System.Collections.Generic.List<int> { -1 };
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

            int rows = Mathf.RoundToInt(SegmentLength / rowLength);
            for (int row = 0; row < rows; row++)
            {
                float z0 = row * rowLength;
                float z1 = z0 + rowLength;
                bool mowed = Mathf.FloorToInt(z0 / 5f) % 2 == 1;

                for (int column = 0; column < fills.Count; column++)
                {
                    Color color;
                    int fill = fills[column];
                    if (fill == -1)
                    {
                        color = Shoulder;
                    }
                    else if (fill == -2)
                    {
                        color = LaneStripe;
                    }
                    else
                    {
                        color = fill % 2 == 0 ? GrassA : GrassB;
                    }

                    if (mowed && fill >= 0)
                    {
                        color *= 0.94f;
                        color.a = 1f;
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
            }

            return builder.ToMesh("Meadow_Ground", CurvePadding);
        }

        /// <summary>A cream picket fence along Z, centred on x = 0, 30m long. Replaces the grey rails.</summary>
        public static Mesh Fence()
        {
            var builder = new EdgePalsMeshBuilder();
            const float postSpacing = 1.5f;

            // Two long rails, segmented so they bend smoothly with the curved world.
            // Square-section on purpose: at fence size the toon shading reads them as soft, and
            // rounding every picket costs about 100 triangles each across six visible segments.
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.22f, SegmentLength * 0.5f)),
                new Vector3(0.07f, 0.08f, SegmentLength), 0f, 0, Cream, 2.5f);
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.45f, SegmentLength * 0.5f)),
                new Vector3(0.07f, 0.08f, SegmentLength), 0f, 0, Cream, 2.5f);

            // Pickets offset so no picket sits on a segment seam.
            for (float z = postSpacing * 0.5f; z < SegmentLength; z += postSpacing)
            {
                builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.30f, z)),
                    new Vector3(0.10f, 0.60f, 0.10f), 0f, 0, Cream, 10f);
            }

            return builder.ToMesh("Meadow_Fence", CurvePadding);
        }

        // -----------------------------------------------------------------
        // Roadside dressing
        // -----------------------------------------------------------------

        /// <summary>
        /// Height of the grassy verge beside the track. A function of x and of z modulo the
        /// segment length, so every segment's edges meet whichever segment comes next.
        /// </summary>
        public static float VergeHeight(float x, float z)
        {
            // Shared with runtime prop placement, so props always stand on the ground.
            return MeadowGround.VergeHeight(x, z);
        }

        /// <summary>
        /// Roadside dressing from a <see cref="PropSet"/>: the verge, plus every baked prop
        /// chosen by <see cref="PropPlacer"/> for this seed, merged into one solid and one foliage
        /// mesh. Runtime props use the same placer and avoid these positions.
        /// </summary>
        public static void SegmentDressing(int seed, float trackEdge, PropSet props, out Mesh solid, out Mesh foliage, string meshName)
        {
            if (props == null || !props.HasAny(PropPlacementMode.BakedIntoSegment))
            {
                SegmentDressing(seed, trackEdge, out solid, out foliage, meshName);
                return;
            }

            var solidBuilder = new EdgePalsMeshBuilder();
            var foliageBuilder = new EdgePalsMeshBuilder();
            AddVerge(solidBuilder, trackEdge, -1f);
            AddVerge(solidBuilder, trackEdge, +1f);

            var placements = new List<PropInstance>(64);
            PropPlacer.Generate(props, PropPlacementMode.BakedIntoSegment, seed, trackEdge, SegmentLength, placements);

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

            // A pink blossom tree per side: an accent colour the packs do not have.
            if (props.KeepGeneratedBlossomTrees)
            {
                var random = new System.Random(seed ^ 0x51A7);
                for (int sideIndex = 0; sideIndex < 2; sideIndex++)
                {
                    float side = sideIndex == 0 ? -1f : 1f;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        float x = side * Range(random, trackEdge + 4f, trackEdge + 12f);
                        float z = Range(random, 2f, SegmentLength - 2f);
                        if (IsClear(placements, x, z, 2.2f))
                        {
                            AddTree(solidBuilder, foliageBuilder, random, new Vector3(x, VergeHeight(x, z), z), true);
                            break;
                        }
                    }
                }
            }

            solid = solidBuilder.ToMesh(meshName + "_Solid", CurvePadding);
            foliage = foliageBuilder.ToMesh(meshName + "_Foliage", CurvePadding);
        }

        private static bool IsClear(List<PropInstance> placements, float x, float z, float radius)
        {
            foreach (PropInstance p in placements)
            {
                float minimum = radius + p.Entry.clearance;
                float dx = p.Position.x - x;
                float dz = p.Position.z - z;
                if (dx * dx + dz * dz < minimum * minimum)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Everything beside one segment of track, split into a solid mesh (verge, trunks, rocks)
        /// and a foliage mesh that sways (leaves, bushes, flowers).
        /// </summary>
        public static void SegmentDressing(int seed, float trackEdge, out Mesh solid, out Mesh foliage, string meshName)
        {
            var random = new System.Random(seed);
            var solidBuilder = new EdgePalsMeshBuilder();
            var foliageBuilder = new EdgePalsMeshBuilder();

            AddVerge(solidBuilder, trackEdge, -1f);
            AddVerge(solidBuilder, trackEdge, +1f);

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float side = sideIndex == 0 ? -1f : 1f;

                // Trees, kept well clear of the fence so the lanes stay readable.
                int trees = 3 + random.Next(2);
                for (int i = 0; i < trees; i++)
                {
                    float x = side * Range(random, trackEdge + 3f, trackEdge + 13f);
                    float z = (i + Range(random, 0.15f, 0.85f)) * (SegmentLength / trees);
                    bool blossom = random.NextDouble() < 0.25;
                    AddTree(solidBuilder, foliageBuilder, random, new Vector3(x, VergeHeight(x, z), z), blossom);
                }

                int bushes = 3 + random.Next(3);
                for (int i = 0; i < bushes; i++)
                {
                    float x = side * Range(random, trackEdge + 0.9f, trackEdge + 3.5f);
                    float z = Range(random, 1f, SegmentLength - 1f);
                    AddBush(foliageBuilder, random, new Vector3(x, VergeHeight(x, z), z));
                }

                int flowers = 6 + random.Next(4);
                for (int i = 0; i < flowers; i++)
                {
                    float x = side * Range(random, trackEdge + 0.5f, trackEdge + 6f);
                    float z = Range(random, 0.5f, SegmentLength - 0.5f);
                    AddFlower(foliageBuilder, random, new Vector3(x, VergeHeight(x, z), z));
                }

                int rocks = random.Next(3);
                for (int i = 0; i < rocks; i++)
                {
                    float x = side * Range(random, trackEdge + 1.2f, trackEdge + 8f);
                    float z = Range(random, 1f, SegmentLength - 1f);
                    float size = Range(random, 0.35f, 0.7f);
                    Matrix4x4 m = Matrix4x4.TRS(new Vector3(x, VergeHeight(x, z) + size * 0.3f, z),
                        Quaternion.Euler(0f, Range(random, 0f, 90f), Range(random, -8f, 8f)), Vector3.one);
                    solidBuilder.RoundedBox(m, new Vector3(size * 1.3f, size, size), size * 0.35f, 2, Rock, 10f);
                }
            }

            solid = solidBuilder.ToMesh(meshName + "_Solid", CurvePadding);
            foliage = foliageBuilder.ToMesh(meshName + "_Foliage", CurvePadding);
        }

        internal static void AddVerge(EdgePalsMeshBuilder builder, float trackEdge, float side)
        {
            float[] xs = { trackEdge, trackEdge + 1.5f, trackEdge + 4f, trackEdge + 9f, trackEdge + 17f, trackEdge + 30f };
            const float rowLength = 2.5f;
            int rows = Mathf.RoundToInt(SegmentLength / rowLength);
            int start = builder.VertexCount;

            for (int row = 0; row <= rows; row++)
            {
                float z = row * rowLength;
                for (int c = 0; c < xs.Length; c++)
                {
                    float x = xs[c] * side;
                    float y = VergeHeight(x, z) - 0.02f;

                    // Normal from the height field's slope.
                    float dx = (VergeHeight(x + 0.5f * side, z) - VergeHeight(x - 0.5f * side, z)) * side;
                    float dz = VergeHeight(x, z + 0.5f) - VergeHeight(x, z - 0.5f);
                    var normal = new Vector3(-dx, 1f, -dz).normalized;

                    Color color = Color.Lerp(VergeNear, VergeFar, c / (float)(xs.Length - 1));
                    builder.AddVertex(new Vector3(x, y, z), normal, EdgePalsMeshBuilder.Paint(color), new Vector2(x, z));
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

        private static void AddTree(EdgePalsMeshBuilder solid, EdgePalsMeshBuilder foliage, System.Random random,
            Vector3 root, bool blossom)
        {
            float scale = Range(random, 0.85f, 1.35f);
            float trunkHeight = 1.3f * scale;
            solid.Cylinder(Matrix4x4.Translate(root + Vector3.up * trunkHeight * 0.5f),
                0.16f * scale, trunkHeight, 7, Trunk, 0f, false, 0.12f * scale);

            Color[] palette = blossom ? BlossomColors : LeafColors;
            Vector3 crown = root + Vector3.up * (trunkHeight + 0.55f * scale);
            const int puffs = 3;
            for (int i = 0; i < puffs; i++)
            {
                float radius = Range(random, 0.7f, 1.0f) * scale;
                var offset = new Vector3(Range(random, -0.6f, 0.6f), Range(random, -0.1f, 0.7f), Range(random, -0.6f, 0.6f)) * scale;
                Color leaf = palette[random.Next(palette.Length)];
                foliage.Sphere(Matrix4x4.Translate(crown + offset), Vector3.one * radius, 7, 6, leaf, 0.35f);
            }
        }

        private static void AddBush(EdgePalsMeshBuilder foliage, System.Random random, Vector3 root)
        {
            int puffs = 2 + random.Next(2);
            Color color = LeafColors[random.Next(LeafColors.Length)];
            for (int i = 0; i < puffs; i++)
            {
                float radius = Range(random, 0.35f, 0.6f);
                var offset = new Vector3(Range(random, -0.4f, 0.4f), radius * 0.55f, Range(random, -0.4f, 0.4f));
                foliage.Sphere(Matrix4x4.Translate(root + offset), new Vector3(radius, radius * 0.85f, radius), 7, 4, color, 0.15f);
            }
        }

        private static void AddFlower(EdgePalsMeshBuilder foliage, System.Random random, Vector3 root)
        {
            float height = Range(random, 0.25f, 0.45f);
            foliage.RoundedBox(Matrix4x4.Translate(root + Vector3.up * height * 0.5f),
                new Vector3(0.035f, height, 0.035f), 0f, 0, LeafColors[0], 10f, 0.5f);

            Color petals = FlowerColors[random.Next(FlowerColors.Length)];
            foliage.Sphere(Matrix4x4.Translate(root + Vector3.up * height), new Vector3(0.14f, 0.09f, 0.14f), 5, 4, petals, 1f);
        }

        // -----------------------------------------------------------------
        // Backdrop
        // -----------------------------------------------------------------

        /// <summary>
        /// Rolling hills on both sides, from 40m out to 110m. Periodic in Z with period
        /// <paramref name="period"/>, so the backdrop can wrap invisibly as it follows the camera.
        /// </summary>
        public static Mesh Hills(float period, float zStart, float zEnd)
        {
            var builder = new EdgePalsMeshBuilder();
            float[] xs = { 30f, 42f, 55f, 70f, 90f, 115f };
            const float rowLength = 5f;
            int rows = Mathf.CeilToInt((zEnd - zStart) / rowLength);

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float side = sideIndex == 0 ? -1f : 1f;
                int start = builder.VertexCount;

                for (int row = 0; row <= rows; row++)
                {
                    float z = zStart + row * rowLength;
                    for (int c = 0; c < xs.Length; c++)
                    {
                        float x = xs[c] * side;
                        float y = HillHeight(xs[c], z, period, side);
                        float dx = (HillHeight(xs[c] + 1f, z, period, side) - HillHeight(xs[c] - 1f, z, period, side)) * 0.5f;
                        float dz = (HillHeight(xs[c], z + 1f, period, side) - HillHeight(xs[c], z - 1f, period, side)) * 0.5f;
                        var normal = new Vector3(-dx * side, 1f, -dz).normalized;
                        Color color = Color.Lerp(new Color(0.58f, 0.85f, 0.52f), new Color(0.70f, 0.86f, 0.70f), c / (float)(xs.Length - 1));
                        builder.AddVertex(new Vector3(x, y, z), normal, EdgePalsMeshBuilder.Paint(color), new Vector2(x, z));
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

            return builder.ToMesh("Meadow_Hills", new Vector3(5f, 60f, 5f));
        }

        private static float HillHeight(float distance, float z, float period, float side)
        {
            float phase = (z / period) * Mathf.PI * 2f;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 60f, distance));
            float big = Mathf.Sin(phase * 2f + side * 0.7f) * 0.5f + 0.5f;
            float small = Mathf.Sin(phase * 5f + side * 2.1f + distance * 0.05f) * 0.5f + 0.5f;
            return 2f + rise * (6f + big * 9f + small * 4f);
        }

        /// <summary>
        /// Puffy cumulus clouds high above the meadow, one pattern repeated every
        /// <paramref name="period"/> metres from z = 0 to 3 x period. The backdrop lags the camera
        /// by less than one period, so three copies always cover the 140m view and it wraps invisibly.
        /// </summary>
        public static Mesh Clouds(int seed, float period)
        {
            var builder = new EdgePalsMeshBuilder();
            const int count = 5;

            for (int copy = 0; copy < 3; copy++)
            {
                var random = new System.Random(seed);
                AddCloudPattern(builder, random, count, period, copy * period);
            }

            return builder.ToMesh("Meadow_Clouds", new Vector3(5f, 60f, 5f));
        }

        private static void AddCloudPattern(EdgePalsMeshBuilder builder, System.Random random, int count, float period, float zOffset)
        {
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                var centre = new Vector3(side * Range(random, 14f, 55f), Range(random, 20f, 30f),
                    zOffset + (i + Range(random, 0f, 0.6f)) * (period / count));
                int puffs = 4 + random.Next(3);
                for (int p = 0; p < puffs; p++)
                {
                    float radius = Range(random, 2.2f, 3.6f);
                    var offset = new Vector3((p - puffs * 0.5f) * 2.4f, Range(random, -0.5f, 1.4f), Range(random, -1.5f, 1.5f));
                    builder.Sphere(Matrix4x4.Translate(centre + offset), new Vector3(radius, radius * 0.75f, radius), 8, 4, White);
                }
            }
        }

        /// <summary>Sky dome around the camera. Faces both ways (the shader culls nothing).</summary>
        public static Mesh SkyDome(float radius)
        {
            var builder = new EdgePalsMeshBuilder();
            builder.Sphere(Matrix4x4.identity, Vector3.one * radius, 24, 16, White);
            Mesh mesh = builder.ToMesh("Sky_Dome", Vector3.zero);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2f);
            return mesh;
        }

        /// <summary>A flat 1x1 quad on the XZ plane for blob shadows.</summary>
        public static Mesh BlobQuad()
        {
            var builder = new EdgePalsMeshBuilder();
            Color paint = EdgePalsMeshBuilder.Paint(White);
            int a = builder.AddVertex(new Vector3(-0.5f, 0f, -0.5f), Vector3.up, paint, new Vector2(0f, 0f));
            int b = builder.AddVertex(new Vector3(0.5f, 0f, -0.5f), Vector3.up, paint, new Vector2(1f, 0f));
            int c = builder.AddVertex(new Vector3(0.5f, 0f, 0.5f), Vector3.up, paint, new Vector2(1f, 1f));
            int d = builder.AddVertex(new Vector3(-0.5f, 0f, 0.5f), Vector3.up, paint, new Vector2(0f, 1f));
            builder.AddQuad(a, b, c, d);
            return builder.ToMesh("Blob_Quad", new Vector3(0.5f, 2f, 0.5f));
        }

        // -----------------------------------------------------------------
        // Collectibles
        // -----------------------------------------------------------------

        /// <summary>
        /// A chunky Paw Coin standing upright (faces along Z) with a chamfered rim. The faces map
        /// the full UV square, where the coin material's paw texture is drawn.
        /// </summary>
        public static Mesh Coin(float radius, float thickness, float bevel)
        {
            var builder = new EdgePalsMeshBuilder();
            const int sides = 14;
            Color paint = EdgePalsMeshBuilder.Paint(White);
            float faceZ = thickness * 0.5f;
            float innerRadius = radius - bevel;

            for (int face = 0; face < 2; face++)
            {
                float z = face == 0 ? faceZ : -faceZ;
                Vector3 normal = face == 0 ? Vector3.forward : Vector3.back;
                int centre = builder.AddVertex(new Vector3(0f, 0f, z), normal, paint, new Vector2(0.5f, 0.5f));
                int ring = builder.VertexCount;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    float x = Mathf.Cos(angle) * innerRadius;
                    float y = Mathf.Sin(angle) * innerRadius;
                    float u = (face == 0 ? x : -x) / (radius * 2f) + 0.5f;
                    builder.AddVertex(new Vector3(x, y, z), normal, paint, new Vector2(u, y / (radius * 2f) + 0.5f));
                }

                for (int s = 0; s < sides; s++)
                {
                    builder.AddTriangle(centre, ring + s, ring + s + 1);
                }
            }

            // Chamfered rim: inner front edge -> outer front -> outer back -> inner back.
            float[] ringRadius = { innerRadius, radius, radius, innerRadius };
            float[] ringZ = { faceZ, faceZ - bevel, -faceZ + bevel, -faceZ };
            int rimStart = builder.VertexCount;
            for (int r = 0; r < 4; r++)
            {
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    Vector3 normal = r == 0 ? (radial + Vector3.forward).normalized
                        : r == 3 ? (radial + Vector3.back).normalized : radial;
                    builder.AddVertex(radial * ringRadius[r] + new Vector3(0f, 0f, ringZ[r]), normal, paint, new Vector2(0.02f, 0.02f));
                }
            }

            int row = sides + 1;
            for (int r = 0; r < 3; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = rimStart + r * row + s;
                    builder.AddQuad(a, a + 1, a + row + 1, a + row);
                }
            }

            return builder.ToMesh("Collectible_Coin", new Vector3(0.3f, 2f, 0.3f));
        }

        /// <summary>A puffy five-pointed star, faceted like a gem, standing upright and facing Z.</summary>
        public static Mesh Star(float outerRadius, float innerRadius, float depth)
        {
            var builder = new EdgePalsMeshBuilder();
            Color paint = EdgePalsMeshBuilder.Paint(White);
            var rim = new Vector3[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? outerRadius : innerRadius;
                rim[i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
            }

            // Each facet gets its own vertices (flat shading), which is what makes it sparkle.
            for (int face = 0; face < 2; face++)
            {
                var apex = new Vector3(0f, 0f, face == 0 ? depth : -depth);
                for (int i = 0; i < 10; i++)
                {
                    Vector3 p0 = rim[i];
                    Vector3 p1 = rim[(i + 1) % 10];
                    Vector3 normal = Vector3.Cross(p1 - p0, apex - p0).normalized;
                    if (Vector3.Dot(normal, apex) < 0f)
                    {
                        normal = -normal;
                    }

                    int a = builder.AddVertex(apex, normal, paint, new Vector2(0.5f, 0.5f));
                    int b = builder.AddVertex(p0, normal, paint, new Vector2(0.5f, 0.5f));
                    int c = builder.AddVertex(p1, normal, paint, new Vector2(0.5f, 0.5f));
                    builder.AddTriangle(a, b, c);
                }
            }

            return builder.ToMesh("Collectible_Star", new Vector3(0.3f, 2f, 0.3f));
        }

        // -----------------------------------------------------------------
        // Obstacles (each one mesh, one draw)
        // -----------------------------------------------------------------

        /// <summary>Toy fence: coral and cream pickets on two rails. Stays inside the 0-0.9m jump band.</summary>
        public static Mesh ToyFence()
        {
            var builder = new EdgePalsMeshBuilder();
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.25f, 0f)), new Vector3(2.0f, 0.12f, 0.12f), 0.05f, 2, Cream, 10f);
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.55f, 0f)), new Vector3(2.0f, 0.12f, 0.12f), 0.05f, 2, Cream, 10f);

            for (int i = 0; i < 5; i++)
            {
                float x = -0.8f + i * 0.4f;
                Color color = i % 2 == 0 ? Coral : Sunshine;
                builder.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.38f, 0.07f)), new Vector3(0.22f, 0.76f, 0.1f), 0.08f, 1, color, 10f);
                builder.Sphere(Matrix4x4.Translate(new Vector3(x, 0.8f, 0.07f)), Vector3.one * 0.09f, 6, 4, Cream);
            }

            return builder.ToMesh("Obstacle_ToyFence", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Flower arch: rounded mint posts and a lavender beam covered in flowers. Gap below 1.1m.</summary>
        public static Mesh FlowerArch()
        {
            var builder = new EdgePalsMeshBuilder();
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(-1.05f, 1.1f, 0f)), new Vector3(0.3f, 2.2f, 0.4f), 0.12f, 1, Mint, 10f);
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(1.05f, 1.1f, 0f)), new Vector3(0.3f, 2.2f, 0.4f), 0.12f, 1, Mint, 10f);
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 1.78f, 0f)), new Vector3(2.5f, 1.24f, 0.42f), 0.25f, 2, Lavender, 10f);

            Color[] petals = { Coral, Sunshine, Pink, White };
            for (int i = 0; i < 7; i++)
            {
                float x = -0.9f + i * 0.3f;
                float y = 1.55f + (i % 2) * 0.35f;
                Color color = petals[i % petals.Length];
                builder.Sphere(Matrix4x4.Translate(new Vector3(x, y, -0.24f)), new Vector3(0.16f, 0.16f, 0.07f), 7, 4, color);
                builder.Sphere(Matrix4x4.Translate(new Vector3(x, y, -0.29f)), Vector3.one * 0.06f, 5, 4, Sunshine);
                builder.Sphere(Matrix4x4.Translate(new Vector3(x, y, 0.24f)), new Vector3(0.16f, 0.16f, 0.07f), 7, 4, color);
            }

            return builder.ToMesh("Obstacle_FlowerArch", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Wooden toy crate: rounded caramel box with darker plank frames on every side.</summary>
        public static Mesh Crate()
        {
            var builder = new EdgePalsMeshBuilder();
            const float size = 1.7f;
            builder.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.85f, 0f)), Vector3.one * size, 0.18f, 2, Caramel, 10f);

            // A frame of slightly proud planks around the four vertical faces.
            const float proud = 0.04f;
            const float plank = 0.2f;
            for (int face = 0; face < 4; face++)
            {
                Quaternion rotation = Quaternion.Euler(0f, face * 90f, 0f);
                Matrix4x4 m = Matrix4x4.TRS(new Vector3(0f, 0.85f, 0f), rotation, Vector3.one);
                float faceOffset = size * 0.5f + proud * 0.5f - 0.02f;
                builder.RoundedBox(m * Matrix4x4.Translate(new Vector3(0f, 0.62f, faceOffset)), new Vector3(1.35f, plank, proud), 0.03f, 1, CaramelDark, 10f);
                builder.RoundedBox(m * Matrix4x4.Translate(new Vector3(0f, -0.62f, faceOffset)), new Vector3(1.35f, plank, proud), 0.03f, 1, CaramelDark, 10f);
                builder.RoundedBox(m * Matrix4x4.TRS(new Vector3(0f, 0f, faceOffset), Quaternion.Euler(0f, 0f, 45f), Vector3.one),
                    new Vector3(1.55f, plank * 0.9f, proud), 0.03f, 1, CaramelDark, 10f);
            }

            return builder.ToMesh("Obstacle_Crate", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>A striped beach ball, centred on its origin.</summary>
        public static Mesh BeachBall(float radius)
        {
            var builder = new EdgePalsMeshBuilder();
            Color[] stripes = { Coral, White, Sunshine, White, SkyBlue, White, Mint, White };
            builder.Sphere(Matrix4x4.identity, Vector3.one * radius, 16, 8, White, 0f, stripes);
            return builder.ToMesh("Obstacle_BeachBall", new Vector3(0.5f, 20f, 0.5f));
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
