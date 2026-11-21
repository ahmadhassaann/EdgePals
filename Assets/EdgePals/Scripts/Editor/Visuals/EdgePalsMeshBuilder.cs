using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Visuals
{
    /// <summary>
    /// Accumulates rounded, vertex-coloured geometry and turns it into one Mesh.
    ///
    /// Everything EdgePals generates for the Sunny Toybox look goes through here: rounded
    /// boxes, spheres, capsules, cylinders, and copies of existing meshes. Merging many small
    /// shapes into one mesh with vertex colours is what keeps the draw-call count low enough
    /// for the Vivo Y20: one material, one draw, however many shapes.
    ///
    /// Vertex colours are stored in linear space (the project's colour space), and the alpha
    /// channel carries the foliage sway weight (0 rooted, 1 free).
    /// </summary>
    internal sealed class EdgePalsMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector3> _normals = new List<Vector3>(1024);
        private readonly List<Color> _colors = new List<Color>(1024);
        private readonly List<Vector2> _uvs = new List<Vector2>(1024);
        private readonly List<int> _triangles = new List<int>(4096);

        public int VertexCount => _vertices.Count;

        public int TriangleCount => _triangles.Count / 3;

        // -----------------------------------------------------------------
        // Low level
        // -----------------------------------------------------------------

        public int AddVertex(Vector3 position, Vector3 normal, Color color, Vector2 uv)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _colors.Add(color);
            _uvs.Add(uv);
            return _vertices.Count - 1;
        }

        /// <summary>Adds a triangle facing the way its vertex normals point, whatever order it is given in.</summary>
        public void AddTriangle(int a, int b, int c)
        {
            Vector3 faceNormal = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
            Vector3 vertexNormal = _normals[a] + _normals[b] + _normals[c];

            if (Vector3.Dot(faceNormal, vertexNormal) >= 0f)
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

        public void AddQuad(int a, int b, int c, int d)
        {
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        /// <summary>Linear-space colour with the sway weight in alpha.</summary>
        public static Color Paint(Color srgb, float sway = 0f)
        {
            Color linear = srgb.linear;
            linear.a = sway;
            return linear;
        }

        // -----------------------------------------------------------------
        // Shapes
        // -----------------------------------------------------------------

        /// <summary>
        /// A box with rounded edges and corners. Long sides are split into segments no longer
        /// than <paramref name="maxSegment"/> so the curved-world bend stays smooth.
        /// </summary>
        public void RoundedBox(Matrix4x4 transform, Vector3 size, float radius, int arcSteps, Color color,
            float maxSegment = 2.5f, float sway = 0f)
        {
            Vector3 half = size * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.95f);
            arcSteps = r <= 0.0001f ? 0 : Mathf.Max(1, arcSteps);

            List<float> xs = AxisCoordinates(half.x, r, arcSteps, maxSegment);
            List<float> ys = AxisCoordinates(half.y, r, arcSteps, maxSegment);
            List<float> zs = AxisCoordinates(half.z, r, arcSteps, maxSegment);
            Color paint = Paint(color, sway);

            // Each of the six faces is a grid over the other two axes.
            AddRoundedFace(transform, half, r, 0, +1, ys, zs, paint);
            AddRoundedFace(transform, half, r, 0, -1, ys, zs, paint);
            AddRoundedFace(transform, half, r, 1, +1, zs, xs, paint);
            AddRoundedFace(transform, half, r, 1, -1, zs, xs, paint);
            AddRoundedFace(transform, half, r, 2, +1, xs, ys, paint);
            AddRoundedFace(transform, half, r, 2, -1, xs, ys, paint);
        }

        private void AddRoundedFace(Matrix4x4 transform, Vector3 half, float r, int axis, int sign,
            List<float> uCoords, List<float> vCoords, Color color)
        {
            int uAxis = (axis + 1) % 3;
            int vAxis = (axis + 2) % 3;
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            int start = VertexCount;

            for (int j = 0; j < vCoords.Count; j++)
            {
                for (int i = 0; i < uCoords.Count; i++)
                {
                    Vector3 p = Vector3.zero;
                    p[axis] = half[axis] * sign;
                    p[uAxis] = uCoords[i];
                    p[vAxis] = vCoords[j];

                    Vector3 inner = new Vector3(
                        Mathf.Clamp(p.x, -half.x + r, half.x - r),
                        Mathf.Clamp(p.y, -half.y + r, half.y - r),
                        Mathf.Clamp(p.z, -half.z + r, half.z - r));

                    Vector3 offset = p - inner;
                    Vector3 normal = offset.sqrMagnitude > 1e-10f ? offset.normalized : Vector3.zero;
                    if (normal == Vector3.zero)
                    {
                        normal[axis] = sign;
                    }

                    Vector3 position = r > 0f ? inner + normal * r : p;
                    Vector2 uv = new Vector2(
                        Mathf.InverseLerp(-half[uAxis], half[uAxis], uCoords[i]),
                        Mathf.InverseLerp(-half[vAxis], half[vAxis], vCoords[j]));

                    AddVertex(
                        transform.MultiplyPoint3x4(position),
                        normalMatrix.MultiplyVector(normal).normalized,
                        color,
                        uv);
                }
            }

            int rowLength = uCoords.Count;
            for (int j = 0; j < vCoords.Count - 1; j++)
            {
                for (int i = 0; i < uCoords.Count - 1; i++)
                {
                    int a = start + j * rowLength + i;
                    AddQuad(a, a + 1, a + rowLength + 1, a + rowLength);
                }
            }
        }

        /// <summary>
        /// Coordinates along one axis: arc samples inside the rounded band at each end (spaced so
        /// the projected points are even in angle) and straight segments in between.
        /// </summary>
        private static List<float> AxisCoordinates(float half, float r, int arcSteps, float maxSegment)
        {
            var coords = new List<float>(16);

            for (int k = arcSteps; k >= 1; k--)
            {
                float angle = (k / (float)arcSteps) * 45f * Mathf.Deg2Rad;
                coords.Add(-half + r - r * Mathf.Tan(angle));
            }

            float innerStart = -half + r;
            float innerEnd = half - r;
            int segments = Mathf.Max(1, Mathf.CeilToInt((innerEnd - innerStart) / Mathf.Max(0.05f, maxSegment)));
            for (int s = 0; s <= segments; s++)
            {
                coords.Add(Mathf.Lerp(innerStart, innerEnd, s / (float)segments));
            }

            for (int k = 1; k <= arcSteps; k++)
            {
                float angle = (k / (float)arcSteps) * 45f * Mathf.Deg2Rad;
                coords.Add(half - r + r * Mathf.Tan(angle));
            }

            // Remove duplicates where r is zero or the inner span vanishes.
            for (int i = coords.Count - 1; i > 0; i--)
            {
                if (Mathf.Abs(coords[i] - coords[i - 1]) < 1e-5f)
                {
                    coords.RemoveAt(i);
                }
            }

            return coords;
        }

        /// <summary>
        /// An ellipsoid (radii per axis). Optional per-longitude colours paint stripes (a beach
        /// ball) with clean edges, because every longitude column has its own vertices.
        /// </summary>
        public void Sphere(Matrix4x4 transform, Vector3 radii, int longitude, int latitude, Color color,
            float sway = 0f, Color[] stripeColors = null)
        {
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            latitude = Mathf.Max(2, latitude + (latitude % 2));
            Color paint = Paint(color, sway);

            for (int lon = 0; lon < longitude; lon++)
            {
                Color stripe = stripeColors != null && stripeColors.Length > 0
                    ? Paint(stripeColors[lon % stripeColors.Length], sway)
                    : paint;

                int columnStart = VertexCount;
                for (int lat = 0; lat <= latitude; lat++)
                {
                    float v = lat / (float)latitude;
                    float polar = v * Mathf.PI;
                    for (int edge = 0; edge < 2; edge++)
                    {
                        float u = (lon + edge) / (float)longitude;
                        float azimuth = u * Mathf.PI * 2f;
                        var unit = new Vector3(
                            Mathf.Sin(polar) * Mathf.Cos(azimuth),
                            Mathf.Cos(polar),
                            Mathf.Sin(polar) * Mathf.Sin(azimuth));

                        Vector3 position = Vector3.Scale(unit, radii);
                        Vector3 normal = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;

                        AddVertex(
                            transform.MultiplyPoint3x4(position),
                            normalMatrix.MultiplyVector(normal).normalized,
                            stripe,
                            new Vector2(u, 1f - v));
                    }
                }

                for (int lat = 0; lat < latitude; lat++)
                {
                    int a = columnStart + lat * 2;
                    AddQuad(a, a + 1, a + 3, a + 2);
                }
            }
        }

        /// <summary>A capsule standing on Y, like Unity's built-in capsule scaled by <paramref name="radius"/> and <paramref name="height"/>.</summary>
        public void Capsule(Matrix4x4 transform, float radius, float height, int longitude, int latitude, Color color, float sway = 0f)
        {
            float middle = Mathf.Max(0f, height - radius * 2f);
            SphereWithBand(transform, radius, middle, longitude, latitude, color, sway);
        }

        /// <summary>A sphere split at the equator with a cylindrical band of the given height in between.</summary>
        private void SphereWithBand(Matrix4x4 transform, float radius, float band, int longitude, int latitude, Color color, float sway)
        {
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            latitude = Mathf.Max(2, latitude + (latitude % 2));
            Color paint = Paint(color, sway);
            int start = VertexCount;
            int rings = latitude + 2;

            for (int ring = 0; ring < rings; ring++)
            {
                // Rings 0..latitude/2 are the top hemisphere; the equator appears twice, once per half.
                int lat = ring <= latitude / 2 ? ring : ring - 1;
                float polar = (lat / (float)latitude) * Mathf.PI;
                float yOffset = ring <= latitude / 2 ? band * 0.5f : -band * 0.5f;

                for (int lon = 0; lon <= longitude; lon++)
                {
                    float azimuth = (lon / (float)longitude) * Mathf.PI * 2f;
                    var unit = new Vector3(
                        Mathf.Sin(polar) * Mathf.Cos(azimuth),
                        Mathf.Cos(polar),
                        Mathf.Sin(polar) * Mathf.Sin(azimuth));

                    AddVertex(
                        transform.MultiplyPoint3x4(unit * radius + new Vector3(0f, yOffset, 0f)),
                        normalMatrix.MultiplyVector(unit).normalized,
                        paint,
                        new Vector2(lon / (float)longitude, ring / (float)(rings - 1)));
                }
            }

            int row = longitude + 1;
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int lon = 0; lon < longitude; lon++)
                {
                    int a = start + ring * row + lon;
                    AddQuad(a, a + 1, a + row + 1, a + row);
                }
            }
        }

        /// <summary>A cylinder standing on Y from -height/2 to +height/2, with optional caps.</summary>
        public void Cylinder(Matrix4x4 transform, float radius, float height, int sides, Color color,
            float sway = 0f, bool caps = true, float topRadius = -1f)
        {
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            Color paint = Paint(color, sway);
            float top = topRadius < 0f ? radius : topRadius;
            float half = height * 0.5f;
            int start = VertexCount;

            for (int s = 0; s <= sides; s++)
            {
                float angle = (s / (float)sides) * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 normal = (direction + new Vector3(0f, (radius - top) / Mathf.Max(0.001f, height), 0f)).normalized;

                AddVertex(transform.MultiplyPoint3x4(direction * radius + Vector3.down * half),
                    normalMatrix.MultiplyVector(normal).normalized, paint, new Vector2(s / (float)sides, 0f));
                AddVertex(transform.MultiplyPoint3x4(direction * top + Vector3.up * half),
                    normalMatrix.MultiplyVector(normal).normalized, paint, new Vector2(s / (float)sides, 1f));
            }

            for (int s = 0; s < sides; s++)
            {
                int a = start + s * 2;
                AddQuad(a, a + 2, a + 3, a + 1);
            }

            if (!caps)
            {
                return;
            }

            AddCap(transform, normalMatrix, radius, -half, Vector3.down, sides, paint);
            if (top > 0.0001f)
            {
                AddCap(transform, normalMatrix, top, half, Vector3.up, sides, paint);
            }
        }

        private void AddCap(Matrix4x4 transform, Matrix4x4 normalMatrix, float radius, float y, Vector3 normal,
            int sides, Color color)
        {
            Vector3 worldNormal = normalMatrix.MultiplyVector(normal).normalized;
            int centre = AddVertex(transform.MultiplyPoint3x4(new Vector3(0f, y, 0f)), worldNormal, color, new Vector2(0.5f, 0.5f));
            int ringStart = VertexCount;

            for (int s = 0; s <= sides; s++)
            {
                float angle = (s / (float)sides) * Mathf.PI * 2f;
                var point = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                AddVertex(transform.MultiplyPoint3x4(point), worldNormal, color,
                    new Vector2(Mathf.Cos(angle) * 0.5f + 0.5f, Mathf.Sin(angle) * 0.5f + 0.5f));
            }

            for (int s = 0; s < sides; s++)
            {
                AddTriangle(centre, ringStart + s, ringStart + s + 1);
            }
        }

        /// <summary>
        /// Copies a Unity built-in primitive as low-poly, smooth EdgePals geometry, in the
        /// primitive's own unit size. Returns false for anything that is not a built-in primitive.
        /// </summary>
        public bool AppendPrimitive(string builtinMeshName, Matrix4x4 transform, Color color, float sway = 0f)
        {
            switch (builtinMeshName)
            {
                case "Sphere":
                    Sphere(transform, Vector3.one * 0.5f, 12, 8, color, sway);
                    return true;
                case "Capsule":
                    Capsule(transform, 0.5f, 2f, 10, 6, color, sway);
                    return true;
                case "Cylinder":
                    Cylinder(transform, 0.5f, 2f, 12, color, sway);
                    return true;
                case "Cube":
                    RoundedBox(transform, Vector3.one, 0.12f, 2, color, 10f, sway);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Adds a triangle exactly as given, keeping the source mesh's winding.</summary>
        public void AddTriangleRaw(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>
        /// Copies a mesh that already carries EdgePals vertex colours (linear, sway in alpha),
        /// such as a baked prop, keeping those colours.
        /// </summary>
        public void AppendColoredMesh(Mesh mesh, Matrix4x4 transform)
        {
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Color[] colors = mesh.colors;
            Vector2[] uvs = mesh.uv;
            int[] triangles = mesh.triangles;
            int start = VertexCount;

            for (int i = 0; i < vertices.Length; i++)
            {
                AddVertex(
                    transform.MultiplyPoint3x4(vertices[i]),
                    normalMatrix.MultiplyVector(normals.Length == vertices.Length ? normals[i] : Vector3.up).normalized,
                    colors.Length == vertices.Length ? colors[i] : Color.white,
                    uvs.Length == vertices.Length ? uvs[i] : Vector2.zero);
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                AddTriangleRaw(start + triangles[i], start + triangles[i + 1], start + triangles[i + 2]);
            }
        }

        /// <summary>Copies an arbitrary mesh, painted one colour.</summary>
        public void AppendMesh(Mesh mesh, Matrix4x4 transform, Color color, float sway = 0f)
        {
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            int[] triangles = mesh.triangles;
            Color paint = Paint(color, sway);
            int start = VertexCount;

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 normal = normals.Length == vertices.Length ? normals[i] : Vector3.up;
                AddVertex(transform.MultiplyPoint3x4(vertices[i]),
                    normalMatrix.MultiplyVector(normal).normalized,
                    paint,
                    uvs.Length == vertices.Length ? uvs[i] : Vector2.zero);
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                _triangles.Add(start + triangles[i]);
                _triangles.Add(start + triangles[i + 1]);
                _triangles.Add(start + triangles[i + 2]);
            }
        }

        // -----------------------------------------------------------------
        // Output
        // -----------------------------------------------------------------

        /// <summary>
        /// Builds the mesh. Bounds are padded because the curved-world bend moves vertices on the
        /// GPU after culling: without padding, bent geometry could be culled while still visible.
        /// </summary>
        public Mesh ToMesh(string meshName, Vector3 boundsPadding)
        {
            var mesh = new Mesh { name = meshName };
            if (_vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();

            Bounds bounds = mesh.bounds;
            bounds.Expand(boundsPadding * 2f);
            mesh.bounds = bounds;

            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
