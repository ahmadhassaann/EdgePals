using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>A signed distance in cell units (0..1 across the cell): negative inside.</summary>
    internal delegate float Sdf(Vector2 p);

    /// <summary>
    /// A tiny anti-aliased vector painter for the generated HUD icons: shapes are signed
    /// distance functions, painted into a square RGBA cell with one-pixel soft edges.
    /// Coordinates are normalised (0,0 bottom-left, 1,1 top-right). Editor-only.
    /// </summary>
    internal sealed class HudCell
    {
        public readonly int Size;
        public readonly Color[] Pixels;

        public HudCell(int size)
        {
            Size = size;
            Pixels = new Color[size * size];
        }

        public void Fill(Sdf shape, Color color)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                    float coverage = Mathf.Clamp01(0.5f - shape(p) * Size);
                    if (coverage > 0f)
                    {
                        Blend(y * Size + x, color, coverage);
                    }
                }
            }
        }

        /// <summary>Fill with a vertical gradient (top colour at y=1).</summary>
        public void FillGradient(Sdf shape, Color top, Color bottom)
        {
            for (int y = 0; y < Size; y++)
            {
                Color color = Color.Lerp(bottom, top, (y + 0.5f) / Size);
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                    float coverage = Mathf.Clamp01(0.5f - shape(p) * Size);
                    if (coverage > 0f)
                    {
                        Blend(y * Size + x, color, coverage);
                    }
                }
            }
        }

        /// <summary>The shape grown by <paramref name="width"/>: drawn first, it becomes an outline.</summary>
        public void Outline(Sdf shape, float width, Color color)
        {
            Fill(p => shape(p) - width, color);
        }

        /// <summary>A line of the given width along the shape's edge.</summary>
        public void Stroke(Sdf shape, float width, Color color)
        {
            Fill(p => Mathf.Abs(shape(p)) - width * 0.5f, color);
        }

        /// <summary>Outline in <paramref name="edge"/>, then the shape in <paramref name="fill"/>: the standard icon look.</summary>
        public void Icon(Sdf shape, Color fill, Color edge, float edgeWidth = 0.035f)
        {
            Outline(shape, edgeWidth, edge);
            Fill(shape, fill);
        }

        /// <summary>Soft radial glow, white, alpha falling to zero at <paramref name="radius"/>.</summary>
        public void Glow(Vector2 centre, float radius, Color color)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                    float t = 1f - Mathf.Clamp01((p - centre).magnitude / radius);
                    if (t > 0f)
                    {
                        Blend(y * Size + x, color, t * t);
                    }
                }
            }
        }

        private void Blend(int i, Color src, float coverage)
        {
            float a = src.a * coverage;
            Color dst = Pixels[i];
            float outA = a + dst.a * (1f - a);
            if (outA <= 0f)
            {
                return;
            }

            float k = dst.a * (1f - a);
            Pixels[i] = new Color(
                (src.r * a + dst.r * k) / outA,
                (src.g * a + dst.g * k) / outA,
                (src.b * a + dst.b * k) / outA,
                outA);
        }
    }

    /// <summary>Signed distance shapes (Inigo Quilez's formulas, simplified for icons).</summary>
    internal static class Shape
    {
        public static Sdf Circle(Vector2 c, float r)
        {
            return p => (p - c).magnitude - r;
        }

        /// <summary>Approximate ellipse; plenty for icons.</summary>
        public static Sdf Ellipse(Vector2 c, Vector2 r)
        {
            float m = Mathf.Min(r.x, r.y);
            return p =>
            {
                Vector2 q = new Vector2((p.x - c.x) / r.x, (p.y - c.y) / r.y);
                return (q.magnitude - 1f) * m;
            };
        }

        public static Sdf Box(Vector2 c, Vector2 half, float radius = 0f)
        {
            return p =>
            {
                Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(radius, radius);
                Vector2 outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
                return outside.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
            };
        }

        /// <summary>A capsule: a line from a to b with round ends.</summary>
        public static Sdf Segment(Vector2 a, Vector2 b, float r)
        {
            return p =>
            {
                Vector2 pa = p - a;
                Vector2 ba = b - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                return (pa - ba * h).magnitude - r;
            };
        }

        public static Sdf Polygon(params Vector2[] v)
        {
            return p =>
            {
                float d = Vector2.Dot(p - v[0], p - v[0]);
                float s = 1f;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
                {
                    Vector2 e = v[j] - v[i];
                    Vector2 w = p - v[i];
                    Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                    d = Mathf.Min(d, Vector2.Dot(b, b));
                    bool c1 = p.y >= v[i].y;
                    bool c2 = p.y < v[j].y;
                    bool c3 = e.x * w.y > e.y * w.x;
                    if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                    {
                        s = -s;
                    }
                }

                return s * Mathf.Sqrt(d);
            };
        }

        /// <summary>A star with <paramref name="points"/> tips, first tip straight up.</summary>
        public static Sdf Star(Vector2 c, int points, float outer, float inner, float rotationDegrees = 0f)
        {
            var v = new Vector2[points * 2];
            for (int i = 0; i < v.Length; i++)
            {
                float angle = (90f + rotationDegrees) * Mathf.Deg2Rad + i * Mathf.PI / points;
                float r = i % 2 == 0 ? outer : inner;
                v[i] = c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            }

            return Polygon(v);
        }

        /// <summary>Regular polygon (hexagon etc.), flat top for even sides.</summary>
        public static Sdf Regular(Vector2 c, int sides, float r, float rotationDegrees = 0f)
        {
            var v = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (90f + rotationDegrees) * Mathf.Deg2Rad + i * 2f * Mathf.PI / sides;
                v[i] = c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
            }

            return Polygon(v);
        }

        /// <summary>Heart centred on <paramref name="c"/>, about <paramref name="size"/> tall.</summary>
        public static Sdf Heart(Vector2 c, float size)
        {
            return p =>
            {
                // iq's heart, in a unit space where the shape spans y 0..1.
                Vector2 q = (p - c) / size + new Vector2(0f, 0.5f);
                q.x = Mathf.Abs(q.x);
                float d;
                if (q.y + q.x > 1f)
                {
                    d = (q - new Vector2(0.25f, 0.75f)).magnitude - Mathf.Sqrt(2f) / 4f;
                }
                else
                {
                    Vector2 a = q - new Vector2(0f, 1f);
                    float t = Mathf.Max(q.x + q.y, 0f) * 0.5f;
                    Vector2 b = q - new Vector2(t, t);
                    d = Mathf.Sqrt(Mathf.Min(Vector2.Dot(a, a), Vector2.Dot(b, b))) * Mathf.Sign(q.x - q.y);
                }

                return d * size;
            };
        }

        /// <summary>An arc of a ring between two angles (degrees, counter-clockwise from +x).</summary>
        public static Sdf Arc(Vector2 c, float radius, float width, float fromDegrees, float toDegrees)
        {
            Sdf ring = p => Mathf.Abs((p - c).magnitude - radius) - width * 0.5f;
            return p =>
            {
                float angle = Mathf.Atan2(p.y - c.y, p.x - c.x) * Mathf.Rad2Deg;
                if (angle < 0f)
                {
                    angle += 360f;
                }

                float from = Mathf.Repeat(fromDegrees, 360f);
                float to = Mathf.Repeat(toDegrees, 360f);
                bool inside = from <= to ? angle >= from && angle <= to : angle >= from || angle <= to;
                if (inside)
                {
                    return ring(p);
                }

                // Round caps at both ends.
                Vector2 a = c + new Vector2(Mathf.Cos(from * Mathf.Deg2Rad), Mathf.Sin(from * Mathf.Deg2Rad)) * radius;
                Vector2 b = c + new Vector2(Mathf.Cos(to * Mathf.Deg2Rad), Mathf.Sin(to * Mathf.Deg2Rad)) * radius;
                return Mathf.Min((p - a).magnitude, (p - b).magnitude) - width * 0.5f;
            };
        }

        public static Sdf Union(params Sdf[] shapes)
        {
            return p =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < shapes.Length; i++)
                {
                    d = Mathf.Min(d, shapes[i](p));
                }

                return d;
            };
        }

        public static Sdf Subtract(Sdf a, Sdf b)
        {
            return p => Mathf.Max(a(p), -b(p));
        }

        public static Sdf Intersect(Sdf a, Sdf b)
        {
            return p => Mathf.Max(a(p), b(p));
        }

        /// <summary>Rounds every corner by growing the shape (shrink it first to keep its size).</summary>
        public static Sdf Round(Sdf a, float r)
        {
            return p => a(p) - r;
        }

        /// <summary>Rotates a shape about a point.</summary>
        public static Sdf Rotate(Sdf a, Vector2 pivot, float degrees)
        {
            float rad = -degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return p =>
            {
                Vector2 q = p - pivot;
                return a(pivot + new Vector2(q.x * cos - q.y * sin, q.x * sin + q.y * cos));
            };
        }
    }
}
