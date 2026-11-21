using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P17: draws the app icons from our own art - Biscuit's face (the HUD head sprite) on a
    /// sunny sky - entirely on the CPU, so it works in batch mode and needs no extra package.
    ///
    /// Android adaptive icon: a 432 px background layer and a 432 px foreground layer (the face
    /// kept inside the central 66% safe zone, which every launcher mask leaves visible). Plus a
    /// 192 px legacy icon (rounded square) and round icon, a 512 px Play Store icon and a
    /// 1024 x 500 Play feature graphic (all four pets, no text).
    /// </summary>
    public static class EdgePalsAppIcons
    {
        public const string IconFolder = "Assets/EdgePals/Art/AppIcon";
        public const string BackgroundPath = IconFolder + "/AppIcon_Background.png";
        public const string ForegroundPath = IconFolder + "/AppIcon_Foreground.png";
        public const string LegacyPath = IconFolder + "/AppIcon_Legacy.png";
        public const string RoundPath = IconFolder + "/AppIcon_Round.png";
        public const string StoreFolder = "_TempPlanning/Release";

        /// <summary>The owner's icon art (full-bleed square). Used instead of the HUD sprite when present.</summary>
        public const string LogoIconPath = "Assets/EdgePals/Art/Logo/Logo_Icon.png";

        /// <summary>The owner's logo (wordmark with Biscuit, transparent). Used in the menus and the feature graphic.</summary>
        public const string LogoWordmarkPath = "Assets/EdgePals/Art/Logo/Logo_Wordmark.png";

        private const string AtlasPath = "Assets/EdgePals/UI/HUD/HudAtlas.png";

        // The icon art's own sky blue at its edges, so a scaled-down icon blends into its surround.
        private static readonly Color IconEdgeBlue = new Color(33f / 255f, 182f / 255f, 253f / 255f);

        // Sunny Toybox palette (HudTheme sky / mint / sunshine).
        private static readonly Color SkyTop = new Color(0.40f, 0.72f, 0.98f);
        private static readonly Color SkyBottom = new Color(0.62f, 0.88f, 0.98f);
        private static readonly Color Grass = new Color(0.45f, 0.86f, 0.70f);
        private static readonly Color Sun = new Color(1f, 0.87f, 0.40f);

        /// <summary>Writes every icon file. Returns false (and logs why) if the art is missing.</summary>
        public static bool Generate()
        {
            Texture2D atlas = ReadableCopy(AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath));
            if (atlas == null)
            {
                Debug.LogError("[EdgePals] App icons: HUD atlas not found at " + AtlasPath + " (Build Everything first).");
                return false;
            }

            RectInt biscuit;
            if (!SpriteRect("head_biscuit", out biscuit))
            {
                Debug.LogError("[EdgePals] App icons: sprite head_biscuit not found in the HUD atlas.");
                Object.DestroyImmediate(atlas);
                return false;
            }

            Directory.CreateDirectory(IconFolder);
            Directory.CreateDirectory(StoreFolder);

            Texture2D logoIcon = LoadPng(LogoIconPath);
            Texture2D wordmark = LoadPng(LogoWordmarkPath);
            if (logoIcon != null)
            {
                // The owner's icon. Adaptive: the launcher shows only the middle 72 of 108 dp
                // (two thirds), so the whole icon goes there on its own sky blue, and the
                // foreground layer stays empty.
                Save(BackgroundPath, Fitted(432, logoIcon, 0.70f, IconEdgeBlue));
                Save(ForegroundPath, Fitted(432, null, 0f, Color.clear));
                Save(LegacyPath, Mask(Fitted(192, logoIcon, 1f, IconEdgeBlue), 0.18f));
                Save(RoundPath, Mask(Fitted(192, logoIcon, 0.94f, IconEdgeBlue), 0.5f));
                Save(StoreFolder + "/StoreIcon_512.png", Fitted(512, logoIcon, 1f, IconEdgeBlue));
            }
            else
            {
                // Adaptive layers: the launcher crops up to a third away, so the face uses 60%.
                Save(BackgroundPath, Background(432));
                Save(ForegroundPath, Face(432, atlas, biscuit, 0.60f));

                // Legacy and round icons: a whole picture, face a little bigger.
                Texture2D legacy = Composite(192, atlas, biscuit, 0.70f);
                Save(RoundPath, Mask(legacy, 0.5f));
                Save(LegacyPath, Mask(legacy, 0.18f));

                // Play Store icon: full square (Google Play applies its own rounded mask).
                Save(StoreFolder + "/StoreIcon_512.png", Composite(512, atlas, biscuit, 0.68f));
            }

            Save(StoreFolder + "/FeatureGraphic_1024x500.png", wordmark != null ? FeatureGraphicWithLogo(wordmark) : FeatureGraphic(atlas));

            Object.DestroyImmediate(atlas);
            if (logoIcon != null)
            {
                Object.DestroyImmediate(logoIcon);
            }

            if (wordmark != null)
            {
                Object.DestroyImmediate(wordmark);
            }
            AssetDatabase.Refresh();
            foreach (string path in new[] { BackgroundPath, ForegroundPath, LegacyPath, RoundPath })
            {
                ConfigureImporter(path);
            }

            Debug.Log("[EdgePals] App icons written to " + IconFolder + " and " + StoreFolder + ".");
            return true;
        }

        // -----------------------------------------------------------------
        // Pictures
        // -----------------------------------------------------------------

        private static Texture2D Background(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float sunRadius = size * 0.36f;
            var sunCentre = new Vector2(size * 0.5f, size * 0.52f);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                Color sky = Color.Lerp(SkyBottom, SkyTop, v);
                for (int x = 0; x < size; x++)
                {
                    // A soft sunshine halo behind the face, and a hill of grass at the bottom.
                    float d = Vector2.Distance(new Vector2(x, y), sunCentre);
                    float halo = Mathf.Clamp01(1f - (d - sunRadius) / (size * 0.12f));
                    Color c = Color.Lerp(sky, Sun, halo * 0.85f);
                    float hill = size * 0.16f + Mathf.Sin(x / (float)size * Mathf.PI) * size * 0.06f;
                    if (y < hill)
                    {
                        c = Color.Lerp(Grass, c, Mathf.Clamp01((y - hill + 2f) / 2f));
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D Face(int size, Texture2D atlas, RectInt rect, float scale)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var clear = new Color[size * size];
            tex.SetPixels(clear);
            Stamp(tex, atlas, rect, new Vector2(size * 0.5f, size * 0.5f), size * scale);
            tex.Apply();
            return tex;
        }

        private static Texture2D Composite(int size, Texture2D atlas, RectInt rect, float scale)
        {
            Texture2D tex = Background(size);
            Stamp(tex, atlas, rect, new Vector2(size * 0.5f, size * 0.5f), size * scale);
            tex.Apply();
            return tex;
        }

        private static Texture2D FeatureGraphic(Texture2D atlas)
        {
            const int width = 1024;
            const int height = 500;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                Color sky = Color.Lerp(SkyBottom, SkyTop, y / (float)(height - 1));
                for (int x = 0; x < width; x++)
                {
                    float hill = 120f + Mathf.Sin(x / 160f) * 18f;
                    tex.SetPixel(x, y, y < hill ? Grass : sky);
                }
            }

            string[] heads = { "head_luna", "head_biscuit", "head_clover", "head_pepper" };
            float[] sizes = { 180f, 230f, 180f, 180f };
            float[] xs = { 180f, 410f, 640f, 860f };
            for (int i = 0; i < heads.Length; i++)
            {
                if (SpriteRect(heads[i], out RectInt rect))
                {
                    Stamp(tex, atlas, rect, new Vector2(xs[i], 250f + (i == 1 ? 20f : 0f)), sizes[i]);
                }
            }

            tex.Apply();
            return tex;
        }

        /// <summary>A square of <paramref name="fill"/> with <paramref name="art"/> centred at <paramref name="scale"/> of its size (null art = just the fill).</summary>
        private static Texture2D Fitted(int size, Texture2D art, float scale, Color fill)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = fill;
            }

            tex.SetPixels(pixels);
            if (art != null && scale > 0f)
            {
                Stamp(tex, art, new RectInt(0, 0, art.width, art.height), new Vector2(size * 0.5f, size * 0.5f), size * scale);
            }

            tex.Apply();
            return tex;
        }

        /// <summary>Play feature graphic: sky, a meadow and the owner's logo in the middle.</summary>
        private static Texture2D FeatureGraphicWithLogo(Texture2D wordmark)
        {
            const int width = 1024;
            const int height = 500;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                Color sky = Color.Lerp(SkyBottom, SkyTop, y / (float)(height - 1));
                for (int x = 0; x < width; x++)
                {
                    float hill = 110f + Mathf.Sin(x / 160f) * 18f;
                    tex.SetPixel(x, y, y < hill ? Grass : sky);
                }
            }

            // As wide as fits in 900 x 440, centred.
            float logoWidth = Mathf.Min(900f, 440f * wordmark.width / wordmark.height);
            Stamp(tex, wordmark, new RectInt(0, 0, wordmark.width, wordmark.height), new Vector2(width * 0.5f, height * 0.5f + 10f), logoWidth);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// The owner's logo as a UI sprite (imported as Sprite, no mipmaps, at most 1024 px), or null
        /// when the file is not there - the menu builders then keep the text logo.
        /// </summary>
        public static Sprite LogoSprite()
        {
            if (!(AssetImporter.GetAtPath(LogoWordmarkPath) is TextureImporter importer))
            {
                return null;
            }

            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.maxTextureSize != 1024)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(LogoWordmarkPath);
        }

        /// <summary>Reads a PNG straight from disk (always CPU-readable, exact colours). Null when missing.</summary>
        private static Texture2D LoadPng(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            return tex.LoadImage(File.ReadAllBytes(path)) ? tex : null;
        }

        /// <summary>Draws a sprite (bilinear, alpha-blended) centred at <paramref name="centre"/>, <paramref name="width"/> px wide.</summary>
        private static void Stamp(Texture2D target, Texture2D atlas, RectInt rect, Vector2 centre, float width)
        {
            float height = width * rect.height / rect.width;
            int x0 = Mathf.FloorToInt(centre.x - width * 0.5f);
            int y0 = Mathf.FloorToInt(centre.y - height * 0.5f);
            int x1 = Mathf.CeilToInt(centre.x + width * 0.5f);
            int y1 = Mathf.CeilToInt(centre.y + height * 0.5f);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(target.height, y1); y++)
            {
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(target.width, x1); x++)
                {
                    float u = (rect.x + (x + 0.5f - (centre.x - width * 0.5f)) / width * rect.width) / atlas.width;
                    float v = (rect.y + (y + 0.5f - (centre.y - height * 0.5f)) / height * rect.height) / atlas.height;
                    Color src = atlas.GetPixelBilinear(u, v);
                    if (src.a <= 0f)
                    {
                        continue;
                    }

                    Color dst = target.GetPixel(x, y);
                    float a = src.a + dst.a * (1f - src.a);
                    Color rgb = a > 0f ? (src * src.a + dst * dst.a * (1f - src.a)) / a : Color.clear;
                    rgb.a = a;
                    target.SetPixel(x, y, rgb);
                }
            }
        }

        /// <summary>Rounds the corners (radius as a fraction of the size; 0.5 = a circle), with a 1 px soft edge.</summary>
        private static Texture2D Mask(Texture2D source, float radiusFraction)
        {
            int size = source.width;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * radiusFraction;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    Color c = source.GetPixel(x, y);
                    c.a *= Mathf.Clamp01(r - d + 0.5f);
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return tex;
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static bool SpriteRect(string spriteName, out RectInt rect)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AtlasPath))
            {
                if (asset is Sprite sprite && sprite.name == spriteName)
                {
                    Rect r = sprite.textureRect;
                    rect = new RectInt((int)r.x, (int)r.y, (int)r.width, (int)r.height);
                    return true;
                }
            }

            rect = default;
            return false;
        }

        /// <summary>The atlas is not CPU-readable; copy it through a render texture.</summary>
        private static Texture2D ReadableCopy(Texture2D source)
        {
            if (source == null)
            {
                return null;
            }

            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }

        private static void Save(string path, Texture2D texture)
        {
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        private static void ConfigureImporter(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }
    }
}
