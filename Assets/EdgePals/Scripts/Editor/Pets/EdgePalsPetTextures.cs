using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Pets
{
    /// <summary>
    /// Draws the pets' textures in code, so no art download is needed:
    ///
    ///   T_PetFace.png - a 4x2 atlas of 256 px cells. Cells 0-5 are faces (neutral, blink,
    ///   happy, focused, oops, celebrate): big glossy kawaii eyes in the top 60 percent of a
    ///   cell, blush, and a mouth in the bottom 38 percent. Cell 6 is a fluffy fur tuft.
    ///   T_FurNoise.png - 128 px random strand values, sampled point-filtered by the fur shells.
    ///
    /// Shapes are signed-distance functions with one-pixel anti-aliasing, painted in order.
    /// </summary>
    internal static class EdgePalsPetTextures
    {
        private const int Cell = 256;

        private static readonly Color Ink = new Color(0.16f, 0.10f, 0.12f, 1f);
        private static readonly Color Iris = new Color(0.42f, 0.25f, 0.17f, 1f);
        private static readonly Color Shine = Color.white;
        private static readonly Color Blush = new Color(1f, 0.64f, 0.72f, 1f);
        private static readonly Color MouthInside = new Color(0.62f, 0.18f, 0.24f, 1f);
        private static readonly Color Tongue = new Color(1f, 0.55f, 0.62f, 1f);
        private static readonly Color Gold = new Color(1f, 0.80f, 0.25f, 1f);

        private static readonly Vector2 LeftEye = new Vector2(0.28f, 0.68f);
        private static readonly Vector2 RightEye = new Vector2(0.72f, 0.68f);

        public static Texture2D CreateFaceAtlas(string path)
        {
            const int width = Cell * 4;
            const int height = Cell * 2;
            var pixels = new Color[width * height];

            for (int cell = 0; cell < 8; cell++)
            {
                int x0 = (cell % 4) * Cell;
                int y0 = (1 - cell / 4) * Cell;
                for (int y = 0; y < Cell; y++)
                {
                    for (int x = 0; x < Cell; x++)
                    {
                        var p = new Vector2((x + 0.5f) / Cell, (y + 0.5f) / Cell);
                        pixels[(y0 + y) * width + x0 + x] = cell == 6 ? PaintTuft(p) : PaintFace(cell == 7 ? 1 : cell, p);
                    }
                }
            }

            return SavePng(path, width, height, pixels, false, true, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        public static Texture2D CreateFurNoise(string path)
        {
            const int size = 128;
            var random = new System.Random(1234);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float v = (float)random.NextDouble();
                pixels[i] = new Color(v, v, v, 1f);
            }

            return SavePng(path, size, size, pixels, true, false, FilterMode.Point, TextureWrapMode.Repeat);
        }

        // -----------------------------------------------------------------
        // Faces
        // -----------------------------------------------------------------

        private static Color PaintFace(int expression, Vector2 p)
        {
            Color c = Color.clear;

            // Blush on every face.
            c = Over(c, Blush, Ellipse(p, new Vector2(0.11f, 0.47f), new Vector2(0.075f, 0.04f)));
            c = Over(c, Blush, Ellipse(p, new Vector2(0.89f, 0.47f), new Vector2(0.075f, 0.04f)));

            foreach (Vector2 eye in new[] { LeftEye, RightEye })
            {
                bool left = eye.x < 0.5f;
                switch (expression)
                {
                    case 1:
                        c = Over(c, Ink, Arc(p, eye + new Vector2(0f, 0.03f), 0.075f, 200f, 340f, 0.022f));
                        break;
                    case 2:
                        c = Over(c, Ink, Arc(p, eye - new Vector2(0f, 0.04f), 0.075f, 20f, 160f, 0.026f));
                        break;
                    case 3:
                        c = OpenEye(c, p, eye, 0.12f);
                        c = Over(c, Ink, Segment(p, eye + new Vector2(-0.1f, 0.055f), eye + new Vector2(0.1f, 0.055f), 0.022f));
                        c = Erase(c, Box(p, eye + new Vector2(0f, 0.12f), new Vector2(0.12f, 0.06f)));
                        break;
                    case 4:
                        float s = left ? 1f : -1f;
                        c = Over(c, Ink, Segment(p, eye + new Vector2(-0.06f * s, 0.06f), eye + new Vector2(0.05f * s, 0f), 0.022f));
                        c = Over(c, Ink, Segment(p, eye + new Vector2(0.05f * s, 0f), eye + new Vector2(-0.06f * s, -0.06f), 0.022f));
                        break;
                    case 5:
                        c = Over(c, Ink, Star(p, eye, 0.13f, 0.06f));
                        c = Over(c, Gold, Star(p, eye + new Vector2(0f, 0.005f), 0.085f, 0.04f));
                        c = Over(c, Shine, Circle(p, eye + new Vector2(0.03f, 0.04f), 0.022f));
                        break;
                    default:
                        c = OpenEye(c, p, eye, 0.13f);
                        break;
                }
            }

            var mouth = new Vector2(0.5f, 0.22f);
            switch (expression)
            {
                case 2:
                    c = Over(c, MouthInside, HalfDisc(p, mouth + new Vector2(0f, 0.05f), 0.085f));
                    c = Over(c, Tongue, Ellipse(p, mouth - new Vector2(0f, 0.005f), new Vector2(0.045f, 0.028f)) * HalfMask(p, mouth + new Vector2(0f, 0.05f), 0.085f));
                    break;
                case 3:
                    c = Over(c, Ink, Arc(p, mouth + new Vector2(0f, 0.05f), 0.055f, 225f, 315f, 0.018f));
                    break;
                case 4:
                    c = Over(c, MouthInside, Circle(p, mouth, 0.035f));
                    c = Over(c, Ink, Ring(p, mouth, 0.035f, 0.014f));
                    break;
                case 5:
                    c = Over(c, MouthInside, HalfDisc(p, mouth + new Vector2(0f, 0.07f), 0.11f));
                    c = Over(c, Tongue, Ellipse(p, mouth - new Vector2(0f, 0.005f), new Vector2(0.06f, 0.035f)) * HalfMask(p, mouth + new Vector2(0f, 0.07f), 0.11f));
                    break;
                default:
                    // A soft "w" mouth.
                    c = Over(c, Ink, Arc(p, mouth + new Vector2(-0.045f, 0.035f), 0.045f, 200f, 340f, 0.017f));
                    c = Over(c, Ink, Arc(p, mouth + new Vector2(0.045f, 0.035f), 0.045f, 200f, 340f, 0.017f));
                    break;
            }

            return c;
        }

        private static Color OpenEye(Color c, Vector2 p, Vector2 eye, float height)
        {
            c = Over(c, Ink, Ellipse(p, eye, new Vector2(0.095f, height)));
            c = Over(c, Iris, Ellipse(p, eye - new Vector2(0f, height * 0.42f), new Vector2(0.065f, height * 0.45f)) * Ellipse(p, eye, new Vector2(0.095f, height)));
            c = Over(c, Shine, Circle(p, eye + new Vector2(0.03f, height * 0.38f), 0.034f));
            c = Over(c, Shine, Circle(p, eye + new Vector2(-0.032f, -height * 0.32f), 0.015f));
            return c;
        }

        // -----------------------------------------------------------------
        // Tuft
        // -----------------------------------------------------------------

        private static Color PaintTuft(Vector2 p)
        {
            // Three soft flame-shaped locks, light at the tips (multiplied by the fur colour).
            float cover = 0f;
            cover = Mathf.Max(cover, Ellipse(p, new Vector2(0.5f, 0.42f), new Vector2(0.16f, 0.38f)));
            cover = Mathf.Max(cover, Ellipse(Rotate(p, new Vector2(0.5f, 0.1f), 28f), new Vector2(0.5f, 0.42f), new Vector2(0.12f, 0.32f)));
            cover = Mathf.Max(cover, Ellipse(Rotate(p, new Vector2(0.5f, 0.1f), -28f), new Vector2(0.5f, 0.42f), new Vector2(0.12f, 0.32f)));
            float shade = Mathf.Lerp(0.82f, 1.08f, p.y);
            return new Color(shade, shade, shade, cover);
        }

        // -----------------------------------------------------------------
        // Shape coverage (1 inside, 0 outside, ~1 px soft edge)
        // -----------------------------------------------------------------

        private const float Soft = 1.2f / Cell;

        private static float Fill(float signedDistance)
        {
            return Mathf.Clamp01(0.5f - signedDistance / Soft);
        }

        private static float Circle(Vector2 p, Vector2 c, float r)
        {
            return Fill(Vector2.Distance(p, c) - r);
        }

        private static float Ring(Vector2 p, Vector2 c, float r, float thickness)
        {
            return Fill(Mathf.Abs(Vector2.Distance(p, c) - r) - thickness * 0.5f);
        }

        private static float Ellipse(Vector2 p, Vector2 c, Vector2 radii)
        {
            Vector2 q = new Vector2((p.x - c.x) / radii.x, (p.y - c.y) / radii.y);
            float k = q.magnitude;
            return Fill((k - 1f) * Mathf.Min(radii.x, radii.y));
        }

        private static float Box(Vector2 p, Vector2 c, Vector2 half)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
            return Fill(Mathf.Max(d.x, d.y));
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b, float thickness)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Fill(Vector2.Distance(p, a + ab * t) - thickness * 0.5f);
        }

        /// <summary>A stroked arc; angles in degrees, counter-clockwise from +x.</summary>
        private static float Arc(Vector2 p, Vector2 c, float r, float fromDegrees, float toDegrees, float thickness)
        {
            Vector2 d = p - c;
            float angle = Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 360f);
            if (angle >= fromDegrees && angle <= toDegrees)
            {
                return Fill(Mathf.Abs(d.magnitude - r) - thickness * 0.5f);
            }

            // Round caps.
            Vector2 a = c + new Vector2(Mathf.Cos(fromDegrees * Mathf.Deg2Rad), Mathf.Sin(fromDegrees * Mathf.Deg2Rad)) * r;
            Vector2 b = c + new Vector2(Mathf.Cos(toDegrees * Mathf.Deg2Rad), Mathf.Sin(toDegrees * Mathf.Deg2Rad)) * r;
            return Mathf.Max(Circle(p, a, thickness * 0.5f), Circle(p, b, thickness * 0.5f));
        }

        /// <summary>The lower half of a disc (an open smile).</summary>
        private static float HalfDisc(Vector2 p, Vector2 c, float r)
        {
            return Circle(p, c, r) * HalfMask(p, c, r);
        }

        private static float HalfMask(Vector2 p, Vector2 c, float r)
        {
            return Fill(p.y - c.y);
        }

        private static float Star(Vector2 p, Vector2 c, float outer, float inner)
        {
            Vector2 d = p - c;
            float angle = Mathf.Atan2(d.y, d.x) - Mathf.PI * 0.5f;
            float sector = Mathf.Repeat(angle, Mathf.PI * 2f / 5f) / (Mathf.PI * 2f / 5f);
            float radius = Mathf.Lerp(outer, inner, 1f - Mathf.Abs(sector * 2f - 1f));
            return Fill(d.magnitude - radius);
        }

        private static Vector2 Rotate(Vector2 p, Vector2 pivot, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            Vector2 d = p - pivot;
            return pivot + new Vector2(d.x * Mathf.Cos(r) - d.y * Mathf.Sin(r), d.x * Mathf.Sin(r) + d.y * Mathf.Cos(r));
        }

        private static Color Over(Color below, Color paint, float coverage)
        {
            if (coverage <= 0f)
            {
                return below;
            }

            Color result = Color.Lerp(below.a > 0f ? below : new Color(paint.r, paint.g, paint.b, 0f), paint, coverage);
            result.a = Mathf.Max(below.a, coverage);
            return result;
        }

        private static Color Erase(Color c, float coverage)
        {
            c.a *= 1f - coverage;
            return c;
        }

        private static Texture2D SavePng(string path, int width, int height, Color[] pixels, bool linear, bool alpha,
            FilterMode filter, TextureWrapMode wrap)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = !linear;
            importer.alphaIsTransparency = alpha;
            importer.filterMode = filter;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = !linear;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
