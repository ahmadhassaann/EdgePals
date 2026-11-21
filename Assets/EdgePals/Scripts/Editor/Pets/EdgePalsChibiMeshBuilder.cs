using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Pets
{
    /// <summary>
    /// Builds a pet's rigidly skinned mesh from rounded parts, in the pet's Body space at bind
    /// pose, then bakes fur shells into it.
    ///
    /// Vertex layout (read by EdgePals/FluffShell):
    ///   colour.rgb = fur colour (linear), colour.a = fur length mask
    ///   uv0 = fur noise coordinates in metres, uv1 = face/tuft cell coordinates
    ///   uv2 = (shell 0..1, kind: 0 fur, 1 face decal, 2 tuft card)
    /// Every vertex is weighted 100% to one bone, so parts move rigidly with their bones and the
    /// whole pet is still a single skinned draw.
    /// </summary>
    internal sealed class EdgePalsChibiMeshBuilder
    {
        public const float KindFur = 0f;
        public const float KindFace = 1f;
        public const float KindTuft = 2f;

        private readonly List<Vector3> _positions = new List<Vector3>(2048);
        private readonly List<Vector3> _normals = new List<Vector3>(2048);
        private readonly List<Color> _colors = new List<Color>(2048);
        private readonly List<Vector2> _uv0 = new List<Vector2>(2048);
        private readonly List<Vector2> _uv1 = new List<Vector2>(2048);
        private readonly List<float> _kinds = new List<float>(2048);
        private readonly List<int> _bones = new List<int>(2048);
        private readonly List<int> _triangles = new List<int>(8192);

        /// <summary>Colour (sRGB) and fur mask (alpha) for a point, given its unit direction on the part.</summary>
        public delegate Color Painter(Vector3 unitDirection);

        public int TriangleCount => _triangles.Count / 3;

        private int Add(Vector3 position, Vector3 normal, Color srgbWithMask, Vector2 uv0, Vector2 uv1, float kind, int bone)
        {
            Color linear = new Color(srgbWithMask.r, srgbWithMask.g, srgbWithMask.b).linear;
            linear.a = srgbWithMask.a;
            _positions.Add(position);
            _normals.Add(normal.normalized);
            _colors.Add(linear);
            _uv0.Add(uv0);
            _uv1.Add(uv1);
            _kinds.Add(kind);
            _bones.Add(bone);
            return _positions.Count - 1;
        }

        private void Triangle(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(_positions[b] - _positions[a], _positions[c] - _positions[a]);
            if (Vector3.Dot(face, _normals[a] + _normals[b] + _normals[c]) >= 0f)
            {
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(c);
            }
            else
            {
                _triangles.Add(a);
                _triangles.Add(c);
                _triangles.Add(b);
            }
        }

        /// <summary>An ellipsoid part. <paramref name="band"/> > 0 stretches it into a capsule along its local Y.</summary>
        public void Ellipsoid(Vector3 centre, Vector3 radii, Quaternion rotation, int longitude, int latitude,
            Painter paint, int bone, float band = 0f)
        {
            latitude = Mathf.Max(2, latitude + latitude % 2);
            int rings = latitude + (band > 0f ? 2 : 1);
            int start = _positions.Count;
            float circumference = Mathf.PI * (radii.x + radii.z);

            for (int ring = 0; ring < rings; ring++)
            {
                int lat = band > 0f && ring > latitude / 2 ? ring - 1 : ring;
                float polar = lat / (float)latitude * Mathf.PI;
                float offset = band > 0f ? (ring <= latitude / 2 ? band * 0.5f : -band * 0.5f) : 0f;

                for (int lon = 0; lon <= longitude; lon++)
                {
                    float azimuth = lon / (float)longitude * Mathf.PI * 2f;
                    var unit = new Vector3(Mathf.Sin(polar) * Mathf.Sin(azimuth), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Cos(azimuth));
                    Vector3 local = Vector3.Scale(unit, radii) + new Vector3(0f, offset, 0f);
                    Vector3 normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z);
                    Add(centre + rotation * local, rotation * normal, paint(unit),
                        new Vector2(lon / (float)longitude * circumference, (ring / (float)(rings - 1)) * (radii.y * 3f + band)),
                        Vector2.zero, KindFur, bone);
                }
            }

            int row = longitude + 1;
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int lon = 0; lon < longitude; lon++)
                {
                    int a = start + ring * row + lon;
                    Triangle(a, a + 1, a + row + 1);
                    Triangle(a, a + row + 1, a + row);
                }
            }
        }

        /// <summary>A cone (ears): base on local Y = 0, tip at <paramref name="height"/>, flattened by <paramref name="depthScale"/> on Z.</summary>
        public void Cone(Vector3 basePosition, float radius, float height, float depthScale, Quaternion rotation, int sides,
            Color color, int bone)
        {
            int start = _positions.Count;
            for (int s = 0; s <= sides; s++)
            {
                float angle = s / (float)sides * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle) * depthScale);
                Vector3 slope = new Vector3(direction.x, radius / height, direction.z).normalized;
                Add(basePosition + rotation * (direction * radius), rotation * slope, color,
                    new Vector2(s / (float)sides * radius * 6f, 0f), Vector2.zero, KindFur, bone);
                Add(basePosition + rotation * (direction * radius * 0.12f + Vector3.up * height), rotation * slope, color,
                    new Vector2(s / (float)sides * radius * 6f, height), Vector2.zero, KindFur, bone);
            }

            for (int s = 0; s < sides; s++)
            {
                int a = start + s * 2;
                Triangle(a, a + 2, a + 3);
                Triangle(a, a + 3, a + 1);
            }
        }

        /// <summary>
        /// A decal patch on an ellipsoid's surface (the face): azimuth measured from the part's
        /// +Z, polar from its +Y, both in degrees. The patch maps onto <paramref name="vMin"/>..
        /// <paramref name="vMax"/> of an atlas cell, full width.
        /// </summary>
        public void Patch(Vector3 centre, Vector3 radii, Quaternion rotation, float azimuthRange, float polarFrom, float polarTo,
            int columns, int rows, float vMin, float vMax, int bone, float lift = 1.012f)
        {
            int start = _positions.Count;
            for (int r = 0; r <= rows; r++)
            {
                float tPolar = r / (float)rows;
                float polar = Mathf.Lerp(polarFrom, polarTo, tPolar) * Mathf.Deg2Rad;
                for (int c = 0; c <= columns; c++)
                {
                    float tAzimuth = c / (float)columns;
                    float azimuth = Mathf.Lerp(-azimuthRange, azimuthRange, tAzimuth) * Mathf.Deg2Rad;
                    var unit = new Vector3(Mathf.Sin(polar) * Mathf.Sin(azimuth), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Cos(azimuth));
                    Vector3 local = Vector3.Scale(unit, radii * lift);
                    Vector3 normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z);
                    Add(centre + rotation * local, rotation * normal, new Color(1f, 1f, 1f, 0f), Vector2.zero,
                        new Vector2(tAzimuth, Mathf.Lerp(vMax, vMin, tPolar)), KindFace, bone);
                }
            }

            int row = columns + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int a = start + r * row + c;
                    Triangle(a, a + 1, a + row + 1);
                    Triangle(a, a + row + 1, a + row);
                }
            }
        }

        /// <summary>A two-sided fur tuft card, standing on its bottom edge, facing local +Z.</summary>
        public void Tuft(Vector3 bottomCentre, float width, float height, Quaternion rotation, Color color, int bone)
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 normal = rotation * (side == 0 ? Vector3.forward : Vector3.back);
                Color paint = new Color(color.r, color.g, color.b, 0f);
                int a = Add(bottomCentre + rotation * new Vector3(-width * 0.5f, 0f, 0f), normal, paint, Vector2.zero, new Vector2(0f, 0f), KindTuft, bone);
                int b = Add(bottomCentre + rotation * new Vector3(width * 0.5f, 0f, 0f), normal, paint, Vector2.zero, new Vector2(1f, 0f), KindTuft, bone);
                int c = Add(bottomCentre + rotation * new Vector3(width * 0.5f, height, 0f), normal, paint, Vector2.zero, new Vector2(1f, 1f), KindTuft, bone);
                int d = Add(bottomCentre + rotation * new Vector3(-width * 0.5f, height, 0f), normal, paint, Vector2.zero, new Vector2(0f, 1f), KindTuft, bone);
                Triangle(a, b, c);
                Triangle(a, c, d);
            }
        }

        /// <summary>
        /// The final mesh: the base surface, plus <paramref name="shells"/> copies of every fur
        /// triangle (all three vertices with a fur mask), tagged with their shell height.
        /// </summary>
        public Mesh Build(string meshName, int shells, Matrix4x4[] bindposes)
        {
            var positions = new List<Vector3>(_positions);
            var normals = new List<Vector3>(_normals);
            var colors = new List<Color>(_colors);
            var uv0 = new List<Vector2>(_uv0);
            var uv1 = new List<Vector2>(_uv1);
            var uv2 = new List<Vector2>(_positions.Count * (shells + 1));
            var bones = new List<int>(_bones);
            var triangles = new List<int>(_triangles);

            for (int i = 0; i < _positions.Count; i++)
            {
                uv2.Add(new Vector2(0f, _kinds[i]));
            }

            var furTriangles = new List<int>(_triangles.Count);
            for (int t = 0; t < _triangles.Count; t += 3)
            {
                int a = _triangles[t];
                int b = _triangles[t + 1];
                int c = _triangles[t + 2];
                if (IsFur(a) && IsFur(b) && IsFur(c))
                {
                    furTriangles.Add(a);
                    furTriangles.Add(b);
                    furTriangles.Add(c);
                }
            }

            var remap = new int[_positions.Count];
            for (int shell = 1; shell <= shells; shell++)
            {
                float height = shell / (float)shells;
                for (int i = 0; i < remap.Length; i++)
                {
                    remap[i] = -1;
                }

                foreach (int source in furTriangles)
                {
                    if (remap[source] >= 0)
                    {
                        continue;
                    }

                    remap[source] = positions.Count;
                    positions.Add(_positions[source]);
                    normals.Add(_normals[source]);
                    colors.Add(_colors[source]);
                    uv0.Add(_uv0[source]);
                    uv1.Add(_uv1[source]);
                    uv2.Add(new Vector2(height, KindFur));
                    bones.Add(_bones[source]);
                }

                foreach (int source in furTriangles)
                {
                    triangles.Add(remap[source]);
                }
            }

            var mesh = new Mesh { name = meshName };
            if (positions.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            // GPU skinning rewrites stream 0 into a fresh buffer that only carries what it
            // skins (position, normal). Everything else must live in another stream, or the
            // skinned pet loses its colours and fur data and renders black.
            int count = positions.Count;
            mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 2, 1));

            var skinned = new SkinnedStream[count];
            var surface = new SurfaceStream[count];
            for (int i = 0; i < count; i++)
            {
                skinned[i] = new SkinnedStream { Position = positions[i], Normal = normals[i] };
                surface[i] = new SurfaceStream { Color = colors[i], Uv0 = uv0[i], Uv1 = uv1[i], Uv2 = uv2[i] };
            }

            mesh.SetVertexBufferData(skinned, 0, 0, count, 0);
            mesh.SetVertexBufferData(surface, 0, 0, count, 1);
            mesh.SetTriangles(triangles, 0);

            using (var perVertex = new NativeArray<byte>(count, Allocator.Temp))
            using (var weights = new NativeArray<BoneWeight1>(count, Allocator.Temp))
            {
                var bonesPerVertex = perVertex;
                var boneWeights = weights;
                for (int i = 0; i < count; i++)
                {
                    bonesPerVertex[i] = 1;
                    boneWeights[i] = new BoneWeight1 { boneIndex = bones[i], weight = 1f };
                }

                mesh.SetBoneWeights(bonesPerVertex, boneWeights);
            }

            mesh.bindposes = bindposes;
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(1.5f, 1.5f, 1.5f));
            mesh.bounds = bounds;
            return mesh;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SkinnedStream
        {
            public Vector3 Position;
            public Vector3 Normal;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SurfaceStream
        {
            public Color Color;
            public Vector2 Uv0;
            public Vector2 Uv1;
            public Vector2 Uv2;
        }

        private bool IsFur(int vertex)
        {
            return _kinds[vertex] == KindFur && _colors[vertex].a > 0.05f;
        }

        /// <summary>Smooth 0..1 step, for soft colour masks on parts.</summary>
        public static float Smooth(float edge0, float edge1, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));
        }

        public static Color WithMask(Color color, float mask)
        {
            return new Color(color.r, color.g, color.b, mask);
        }

        public static Painter Solid(Color color, float mask)
        {
            return _ => WithMask(color, mask);
        }

        public static Painter Blend(Func<Vector3, float> secondaryAmount, Color primary, Color secondary, Func<Vector3, float> mask)
        {
            return u => WithMask(Color.Lerp(primary, secondary, secondaryAmount(u)), mask(u));
        }
    }
}
