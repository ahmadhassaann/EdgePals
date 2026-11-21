using System;
using System.Collections.Generic;
using System.IO;
using EdgePals.Data;
using EdgePals.PowerUps;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// Draws every HUD sprite into one sprite sheet (the HUD atlas, 2048x2048, 256 px cells),
    /// imports it as a multi-sprite texture (ASTC on Android, no mipmaps), and gives the
    /// generated icons to the pets, worlds, power-ups and signature moves. One texture means
    /// the whole HUD batches into a handful of draw calls.
    /// </summary>
    internal static class EdgePalsHudAtlas
    {
        public const string AtlasPath = "Assets/EdgePals/UI/HUD/HudAtlas.png";
        private const int SheetSize = 2048;
        private const int CellSize = 256;
        private const int Inset = 2;

        internal sealed class Entry
        {
            public string Name;
            public Action<HudCell> Draw;
            public Vector2 Pivot = new Vector2(0.5f, 0.5f);
            public Vector4 Border;
        }

        /// <summary>Paints and imports the sheet; returns the sprites by name.</summary>
        public static Dictionary<string, Sprite> Build(PetCatalog pets, WorldCatalog worlds, PowerUpCatalog powers)
        {
            List<Entry> entries = Describe(pets, worlds, powers);
            Dictionary<string, Sprite> sprites = BakeSheet(AtlasPath, entries);
            AssignIcons(sprites, pets, worlds, powers);
            return sprites;
        }

        /// <summary>Paints the entries into one 2048 sheet at <paramref name="path"/> and imports it as sprites.</summary>
        internal static Dictionary<string, Sprite> BakeSheet(string path, List<Entry> entries)
        {
            int perRow = SheetSize / CellSize;
            if (entries.Count > perRow * perRow)
            {
                throw new InvalidOperationException("Sprite sheet has more sprites than cells: " + path);
            }

            var texture = new Texture2D(SheetSize, SheetSize, TextureFormat.RGBA32, false);
            var clear = new Color[SheetSize * SheetSize];
            texture.SetPixels(clear);
            var metas = new List<SpriteMetaData>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                int cx = i % perRow;
                int cy = perRow - 1 - i / perRow;
                var cell = new HudCell(CellSize - Inset * 2);
                entries[i].Draw(cell);
                texture.SetPixels(cx * CellSize + Inset, cy * CellSize + Inset, cell.Size, cell.Size, cell.Pixels);
                metas.Add(new SpriteMetaData
                {
                    name = entries[i].Name,
                    rect = new Rect(cx * CellSize + Inset, cy * CellSize + Inset, cell.Size, cell.Size),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = entries[i].Pivot,
                    border = entries[i].Border
                });
            }

            texture.Apply();
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = SheetSize;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = SheetSize,
                format = TextureImporterFormat.ASTC_6x6
            });
#pragma warning disable 618
            importer.spritesheet = metas.ToArray();
#pragma warning restore 618
            importer.SaveAndReimport();

            var sprites = new Dictionary<string, Sprite>();
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite)
                {
                    sprites[sprite.name] = sprite;
                }
            }

            return sprites;
        }

        private static List<Entry> Describe(PetCatalog pets, WorldCatalog worlds, PowerUpCatalog powers)
        {
            var list = new List<Entry>();
            void Add(string name, Action<HudCell> draw) => list.Add(new Entry { Name = name, Draw = draw });

            float b = 64f;
            list.Add(new Entry { Name = "panel", Draw = HudIcons.Panel, Border = new Vector4(b, b, b, b) });
            Add("circle", HudIcons.Circle);
            Add("ring", HudIcons.Ring);
            Add("glow", HudIcons.Glow);
            Add("coin", HudIcons.Coin);
            Add("star", HudIcons.Star);
            Add("star_empty", HudIcons.StarEmpty);
            for (int place = 1; place <= 4; place++)
            {
                int p = place;
                Add("medal_" + p, c => HudIcons.Medal(c, p));
            }

            Add("heart", HudIcons.Heart);
            Add("heart_empty", HudIcons.HeartEmpty);
            Add("pause", HudIcons.Pause);
            Add("play", HudIcons.Play);
            Add("restart", HudIcons.Restart);
            Add("gear", HudIcons.Gear);
            Add("home", HudIcons.Home);
            Add("back", HudIcons.Back);
            Add("shield", HudIcons.Shield);
            Add("flag", HudIcons.Flag);
            Add("finish_flag", HudIcons.FinishFlag);
            Add("dial", HudIcons.Dial);
            Add("needle", HudIcons.Needle);
            Add("music", HudIcons.Music);
            Add("sound", HudIcons.Sound);
            Add("sparkle", HudIcons.Sparkle);
            Add("hand", HudIcons.Hand);
            Add("arrow", HudIcons.Arrow);
            Add("confetti_rect", HudIcons.ConfettiRect);
            Add("confetti_dot", HudIcons.ConfettiDot);
            Add("confetti_strip", HudIcons.ConfettiStrip);
            Add("head_fallback", HudIcons.FallbackHead);

            if (pets != null)
            {
                int puppies = 0;
                foreach (PetDefinition pet in pets.Pets)
                {
                    if (pet == null)
                    {
                        continue;
                    }

                    // The second puppy gets perky ears so the two dogs read differently at a glance.
                    bool perky = pet.Species == PetSpecies.Puppy && puppies++ % 2 == 1;
                    PetDefinition captured = pet;
                    Add("head_" + pet.PetId, c => HudIcons.PetHead(c, captured.Species, captured.PrimaryColor,
                        captured.SecondaryColor, captured.AccentColor, perky));
                }
            }

            Add("world_meadow", HudIcons.WorldMeadow);
            Add("world_river", HudIcons.WorldRiver);
            Add("world_snow", HudIcons.WorldSnow);
            Add("world_desert", HudIcons.WorldDesert);
            Add("world_volcano", HudIcons.WorldVolcano);

            Add("power_zoomies", HudIcons.Zoomies);
            Add("power_magnet", HudIcons.Magnet);
            Add("power_spring", HudIcons.Spring);
            Add("power_double", HudIcons.DoubleCoins);
            Add("sig_bark", HudIcons.HappyBark);
            Add("sig_dash", HudIcons.CatDash);
            Add("sig_hop", HudIcons.SuperHop);
            Add("sig_zoomies", HudIcons.MiniZoomies);
            return list;
        }

        /// <summary>Gives each pet, world, power-up and signature move its HUD icon.</summary>
        private static void AssignIcons(Dictionary<string, Sprite> s, PetCatalog pets, WorldCatalog worlds, PowerUpCatalog powers)
        {
            if (pets != null)
            {
                foreach (PetDefinition pet in pets.Pets)
                {
                    if (pet != null && s.TryGetValue("head_" + pet.PetId, out Sprite head))
                    {
                        SetIcon(pet, head);
                    }
                }
            }

            if (worlds != null)
            {
                foreach (WorldTheme world in worlds.Worlds)
                {
                    if (world == null)
                    {
                        continue;
                    }

                    string id = world.WorldId.ToLowerInvariant();
                    string key = id.Contains("river") ? "world_river"
                        : id.Contains("snow") || id.Contains("frost") ? "world_snow"
                        : id.Contains("desert") ? "world_desert"
                        : id.Contains("volcano") ? "world_volcano"
                        : "world_meadow";
                    SetIcon(world, s[key]);
                }
            }

            if (powers == null)
            {
                return;
            }

            foreach (PowerUpDefinition power in powers.PowerUps)
            {
                if (power == null)
                {
                    continue;
                }

                string key = power.Effect == PowerUpEffect.Zoomies ? "power_zoomies"
                    : power.Effect == PowerUpEffect.BubbleShield ? "shield"
                    : power.Effect == PowerUpEffect.PawMagnet ? "power_magnet"
                    : power.Effect == PowerUpEffect.SpringPaws ? "power_spring"
                    : "power_double";
                SetIcon(power, s[key]);
            }

            foreach (SignatureMoveDefinition move in powers.Signatures)
            {
                if (move == null)
                {
                    continue;
                }

                string key = move.Effect == SignatureEffect.HappyBark ? "sig_bark"
                    : move.Effect == SignatureEffect.CatDash ? "sig_dash"
                    : move.Effect == SignatureEffect.SuperHop ? "sig_hop"
                    : "sig_zoomies";
                SetIcon(move, s[key]);
            }
        }

        /// <summary>Every icon field in these assets is a private serialized "icon".</summary>
        private static void SetIcon(UnityEngine.Object target, Sprite sprite)
        {
            var so = new SerializedObject(target);
            SerializedProperty icon = so.FindProperty("icon");
            if (icon == null)
            {
                return;
            }

            icon.objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
