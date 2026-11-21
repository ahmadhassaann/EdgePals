using System.Collections.Generic;
using EdgePals.EditorTools.Visuals;
using EdgePals.Visuals;
using UnityEngine;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>
    /// Mesh helpers shared by every world generator (P07): coloured ground, verges that follow a
    /// world's ground profile, prop baking into solid / foliage / glow meshes, tunnels, signs
    /// and small shape helpers. All vertex-coloured for the shared toon materials.
    /// </summary>
    internal static class EdgePalsWorldMeshes
    {
        public const float SegmentLength = 30f;
        public static readonly Color White = Color.white;
        public static readonly Color Ink = new Color(0.25f, 0.22f, 0.30f);
        public static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        public static readonly Color Sunshine = new Color(1.00f, 0.84f, 0.25f);

        public static Vector3 Pad => EdgePalsMeadowMeshes.CurvePadding;

        /// <summary>Track ground: two alternating lane colours, thin lane stripes, coloured shoulders.</summary>
        public static Mesh Ground(int laneCount, float laneWidth, float shoulder, Color laneA, Color laneB, Color stripe, Color shoulderColor,
            string meshName)
        {
            var builder = new EdgePalsMeshBuilder();
            float trackHalf = laneCount * laneWidth * 0.5f;
            const float stripeHalf = 0.06f;
            const float rowLength = 2.5f;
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

            int rows = Mathf.RoundToInt(SegmentLength / rowLength);
            for (int row = 0; row < rows; row++)
            {
                float z0 = row * rowLength;
                float z1 = z0 + rowLength;
                bool alt = Mathf.FloorToInt(z0 / 5f) % 2 == 1;
                for (int column = 0; column < fills.Count; column++)
                {
                    int fill = fills[column];
                    Color color = fill == -1 ? shoulderColor : fill == -2 ? stripe : (fill % 2 == 0 ? laneA : laneB);
                    if (alt && fill >= 0)
                    {
                        color *= 0.96f;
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

            return builder.ToMesh(meshName, Pad);
        }

        /// <summary>
        /// One side of the ground beside the track, following <paramref name="profile"/>, coloured
        /// by distance (<paramref name="colors"/> per column of <paramref name="xs"/>, absolute distances).
        /// </summary>
        public static void AddSide(EdgePalsMeshBuilder builder, GroundProfile profile, float side, float[] xs, Color[] colors)
        {
            const float rowLength = 2.5f;
            int rows = Mathf.RoundToInt(SegmentLength / rowLength);
            int start = builder.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                float z = row * rowLength;
                for (int c = 0; c < xs.Length; c++)
                {
                    float x = xs[c] * side;
                    float y = WorldGround.Height(profile, x, z) - 0.02f;
                    float dx = (WorldGround.Height(profile, x + 0.5f * side, z) - WorldGround.Height(profile, x - 0.5f * side, z)) * side;
                    float dz = WorldGround.Height(profile, x, z + 0.5f) - WorldGround.Height(profile, x, z - 0.5f);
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

        /// <summary>Gentle verges on both sides (meadow-shaped hills) in the given near and far colours.</summary>
        public static void AddVerges(EdgePalsMeshBuilder builder, Color near, Color mid, Color far)
        {
            float e = WorldGround.TrackEdge;
            float[] xs = { e, e + 1.5f, e + 4f, e + 9f, e + 17f, e + 30f };
            Color[] colors = { near, near, mid, mid, far, far };
            AddSide(builder, GroundProfile.MeadowVerge, -1f, xs, colors);
            AddSide(builder, GroundProfile.MeadowVerge, 1f, xs, colors);
        }

        /// <summary>
        /// Bakes a PropSet's baked props for one segment into the three dressing builders:
        /// foliage props sway, glow props go to the emissive mesh, the rest are solid.
        /// </summary>
        public static void BakeProps(PropSet props, int seed, EdgePalsMeshBuilder solid, EdgePalsMeshBuilder foliage,
            EdgePalsMeshBuilder glow, ICollection<GameObject> glowPrefabs)
        {
            var placements = new List<PropInstance>(64);
            PropPlacer.Generate(props, PropPlacementMode.BakedIntoSegment, seed, WorldGround.TrackEdge, SegmentLength, placements);
            foreach (PropInstance placement in placements)
            {
                var filter = placement.Entry.prefab.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 m = Matrix4x4.TRS(placement.Position, Quaternion.Euler(0f, placement.Yaw, 0f), Vector3.one * placement.Scale);
                EdgePalsMeshBuilder target = placement.Entry.isFoliage ? foliage
                    : glow != null && glowPrefabs != null && glowPrefabs.Contains(placement.Entry.prefab) ? glow
                    : solid;
                target.AppendColoredMesh(filter.sharedMesh, m);
            }
        }

        /// <summary>A short open cylinder between two points.</summary>
        public static void Tube(EdgePalsMeshBuilder b, Vector3 from, Vector3 to, float radius, Color color, int sides = 6, float sway = 0f)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 0.0001f)
            {
                return;
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction / length);
            b.Cylinder(Matrix4x4.TRS((from + to) * 0.5f, rotation, Vector3.one), radius, length + radius * 0.6f, sides, color, sway, false);
        }

        /// <summary>
        /// A half-cylinder tunnel over the track from z0 to z1. Inside faces point at the axis
        /// (lit as if by the glow material), the outer shell is separate (<paramref name="outer"/>).
        /// </summary>
        public static void Tunnel(EdgePalsMeshBuilder inner, EdgePalsMeshBuilder outer, float radius, float z0, float z1,
            Color innerA, Color innerB, Color outerColor)
        {
            const int steps = 14;
            int rows = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 2.5f));
            for (int pass = 0; pass < 2; pass++)
            {
                EdgePalsMeshBuilder b = pass == 0 ? inner : outer;
                if (b == null)
                {
                    continue;
                }

                float r = pass == 0 ? radius : radius + 0.6f;
                int start = b.VertexCount;
                for (int row = 0; row <= rows; row++)
                {
                    float z = Mathf.Lerp(z0, z1, row / (float)rows);
                    for (int s = 0; s <= steps; s++)
                    {
                        float a = Mathf.PI * s / steps;
                        var p = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.9f, z);
                        Vector3 outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        Vector3 normal = pass == 0 ? -outward : outward;
                        Color c = pass == 1 ? outerColor : ((s + row) % 2 == 0 ? innerA : innerB);
                        b.AddVertex(p, normal, EdgePalsMeshBuilder.Paint(c), new Vector2(s, z));
                    }
                }

                for (int row = 0; row < rows; row++)
                {
                    for (int s = 0; s < steps; s++)
                    {
                        int a = start + row * (steps + 1) + s;
                        b.AddQuad(a, a + 1, a + steps + 2, a + steps + 1);
                    }
                }
            }
        }

        /// <summary>A big round sign facing the racers, centred at (0, y, z): coloured rim, white face.</summary>
        public static void Sign(EdgePalsMeshBuilder b, float y, float z, Color rim)
        {
            Quaternion facing = Quaternion.Euler(90f, 0f, 0f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, y, z - 0.05f), facing, Vector3.one), 1.25f, 0.3f, 24, rim);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, y, z - 0.21f), facing, Vector3.one), 1.05f, 0.04f, 24, White);
        }

        /// <summary>A flat paw print facing -Z (pad and four toes), as a carved or painted emblem.</summary>
        public static void PawPrint(EdgePalsMeshBuilder b, Vector3 centre, float size, Color color, float depth = 0.04f)
        {
            b.Sphere(Matrix4x4.Translate(centre + new Vector3(0f, -0.12f, 0f) * size), new Vector3(0.24f, 0.2f, depth) * size, 10, 5, color);
            float[] toesX = { -0.24f, -0.09f, 0.09f, 0.24f };
            float[] toesY = { 0.1f, 0.2f, 0.2f, 0.1f };
            for (int i = 0; i < 4; i++)
            {
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(toesX[i], toesY[i], 0f) * size), new Vector3(0.08f, 0.1f, depth) * size, 8, 4, color);
            }
        }

        /// <summary>
        /// A cute face: two dark eyes with highlights, rosy cheeks and a smile (for snowmen, sphinxes,
        /// ember-rocks). <paramref name="toward"/> is the viewer's Z direction: -1 faces -Z (the
        /// racers), +1 faces +Z (side props, which PropPlacer turns to face the track).
        /// </summary>
        public static void Face(EdgePalsMeshBuilder b, Vector3 centre, float size, Color cheek, float toward = -1f)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(side * 0.18f, 0.06f, 0f) * size), new Vector3(0.07f, 0.09f, 0.04f) * size, 6, 3, Ink);
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(side * 0.18f - 0.02f, 0.09f, toward * 0.03f) * size), Vector3.one * 0.025f * size, 4, 2, White);
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(side * 0.3f, -0.08f, -toward * 0.01f) * size), new Vector3(0.07f, 0.04f, 0.02f) * size, 5, 2, cheek);
            }

            for (int i = 0; i < 5; i++)
            {
                float t = (i - 2) / 2f;
                b.Sphere(Matrix4x4.Translate(centre + new Vector3(t * 0.11f, -0.1f - (1f - t * t) * 0.05f, 0f) * size),
                    new Vector3(0.035f, 0.025f, 0.03f) * size, 4, 2, Ink);
            }
        }
    }
}
