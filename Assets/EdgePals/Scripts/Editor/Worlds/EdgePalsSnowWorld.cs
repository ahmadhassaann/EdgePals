using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.EditorTools.Visuals;
using EdgePals.Visuals;
using EdgePals.Worlds;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Worlds
{
    /// <summary>
    /// Frosty Peaks (P07): snowy rolling hills, snow-capped pines, smiling snowmen, glinting ice
    /// crystals, cosy cabins with warm windows, distant mountains and an aurora. Obstacles: snow
    /// ridge, rounded icicle arch, ice block, rolling snowball. Gateway in: a glowing ice tunnel.
    /// </summary>
    internal static class EdgePalsSnowWorld
    {
        public const string Id = "snow";
        private const string World = "Snow";
        private const string Folder = EdgePalsWorldContent.WorldsFolder;

        private static readonly Color Snow = new Color(0.97f, 0.98f, 1.00f);
        private static readonly Color SnowShade = new Color(0.86f, 0.90f, 0.98f);
        private static readonly Color Ice = new Color(0.72f, 0.89f, 1.00f);
        private static readonly Color IceDeep = new Color(0.52f, 0.74f, 0.96f);
        private static readonly Color Lavender = new Color(0.80f, 0.74f, 0.96f);
        private static readonly Color Pine = new Color(0.36f, 0.68f, 0.56f);
        private static readonly Color PineDark = new Color(0.28f, 0.56f, 0.50f);
        private static readonly Color Wood = new Color(0.74f, 0.52f, 0.36f);
        private static readonly Color WoodDark = new Color(0.58f, 0.39f, 0.24f);
        private static readonly Color Warm = new Color(1.00f, 0.80f, 0.45f);
        private static readonly Color Coral = EdgePalsWorldMeshes.Coral;
        private static readonly Color Ink = EdgePalsWorldMeshes.Ink;

        public static WorldTheme Build(WorldBuildContext ctx, WorldTheme theme)
        {
            WorldPalette palette = WorldBuildContext.Palette(Folder + "/Palette_Snow.asset", p => p.EditorSetup(
                new Color(0.46f, 0.62f, 0.94f), new Color(0.86f, 0.90f, 1.00f), new Color(0.90f, 0.94f, 1.00f),
                new Color(0.86f, 0.90f, 0.99f), 35f, 125f, 0.95f,
                new Color(1.00f, 0.95f, 0.90f), 1.0f, 35f, -40f,
                new Color(0.86f, 0.88f, 1.00f), new Color(0.92f, 0.94f, 1.00f), new Color(0.90f, 0.95f, 1.00f),
                new[] { Ice, Lavender, Color.white, Warm }, 0.0016f));

            Material glow = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Glow_Snow", "EdgePals/ToonGlow", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetColor("_BaseColor", Color.white);
                m.SetColor("_EmissionColor", new Color(0.85f, 0.93f, 1f));
                m.SetFloat("_EmissionStrength", 0.45f);
                m.SetFloat("_PulseSpeed", 2.2f);
                m.SetFloat("_PulseAmount", 0.4f);
            });
            Material windows = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Glow_Window", "EdgePals/ToonGlow", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.42f));
                m.SetFloat("_EmissionStrength", 0.9f);
                m.SetFloat("_PulseAmount", 0.1f);
            });
            Material tunnel = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Glow_IceTunnel", "EdgePals/ToonGlow", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetColor("_EmissionColor", new Color(0.55f, 0.85f, 1f));
                m.SetFloat("_EmissionStrength", 0.6f);
                m.SetFloat("_PulseSpeed", 1.2f);
                m.SetFloat("_PulseAmount", 0.2f);
            });
            Material aurora = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Ribbon_Aurora", "EdgePals/Ribbon", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.5f));
                m.SetFloat("_TailFade", 0f);
            });
            Material snowflakes = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Snow", "EdgePals/Particle", m =>
            {
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Softness", 0.5f);
            });

            // Props.
            GameObject pine = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_SnowPine", PineTree(4.2f), ctx.Solid);
            GameObject pineSmall = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_SnowPineSmall", PineTree(2.6f), ctx.Solid);
            GameObject snowman = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_Snowman", Snowman(), ctx.Solid);
            GameObject rock = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_SnowRock", SnowRock(), ctx.Solid);
            GameObject bush = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_SnowBush", SnowBush(), ctx.Solid);
            GameObject crystal = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_IceCrystal", IceCrystal(), glow);
            GameObject cabin = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_Cabin", Cabin(out Mesh cabinWindows), ctx.Solid,
                ("Windows", cabinWindows, windows));
            var glowPrefabs = new HashSet<GameObject> { crystal };

            var props = WorldBuildContext.GetOrCreate<PropSet>(Folder + "/PropSet_Snow.asset");
            props.SetEntries(new List<PropEntry>
            {
                WorldBuildContext.Baked(pine, PropSide.Both, 1.2f, 3f, 14f, 1.6f),
                WorldBuildContext.Baked(pineSmall, PropSide.Both, 1.0f, 1.5f, 10f, 1.1f),
                WorldBuildContext.Baked(snowman, PropSide.Both, 0.35f, 1.2f, 5f, 1.0f, false, false),
                WorldBuildContext.Baked(rock, PropSide.Both, 0.5f, 1f, 9f, 0.8f),
                WorldBuildContext.Baked(bush, PropSide.Both, 0.7f, 0.6f, 6f, 0.7f),
                WorldBuildContext.Baked(crystal, PropSide.Both, 0.6f, 0.8f, 7f, 0.6f),
                WorldBuildContext.Hero(cabin, PropSide.Both, 6f, 9f, 3.5f)
            });
            props.SetLayout(6, 1, false, GroundProfile.MeadowVerge);
            EditorUtility.SetDirty(props);

            // Segments.
            TrackConfig config = ctx.Config;
            Mesh ground = EdgePalsWorldPrefabs.Save(EdgePalsWorldMeshes.Ground(config.LaneCount, config.LaneWidth, 0.75f,
                new Color(0.95f, 0.97f, 1.00f), new Color(0.91f, 0.94f, 1.00f), new Color(0.60f, 0.76f, 0.98f), SnowShade, "Snow_Ground"), "Snow_Ground");
            List<SegmentEntry> segments = EdgePalsWorldPrefabs.BuildWorldSegments(ctx.MeadowLibrary, World, (root, dressing, segmentName, seed) =>
            {
                EdgePalsWorldPrefabs.SetGround(root, ground);
                var solid = new EdgePalsMeshBuilder();
                var glowBuilder = new EdgePalsMeshBuilder();
                EdgePalsWorldMeshes.AddVerges(solid, Snow, new Color(0.93f, 0.95f, 1f), SnowShade);
                AddFence(solid, -WorldGround.TrackEdge);
                AddFence(solid, WorldGround.TrackEdge);
                EdgePalsWorldMeshes.BakeProps(props, seed, solid, solid, glowBuilder, glowPrefabs);
                AddGlints(glowBuilder, seed);
                WorldBuildContext.AddDressingPart(dressing, "Solid", solid, World, segmentName, ctx.Solid, true);
                WorldBuildContext.AddDressingPart(dressing, "Glow", glowBuilder, World, segmentName, glow, false);
            });
            TrackSegmentLibrary library = WorldBuildContext.Library(Folder + "/TrackSegmentLibrary_Snow.asset", segments);

            // Obstacle skins.
            var skins = new List<ObstacleSkin>();
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.SmallBarrier, "SmallBarrier", SnowRidge(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.LowTunnel, "LowTunnel", IcicleArch(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.Crate, "Crate", IceBlock(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.MovingSoftObstacle, "BouncyToy", Snowball(), new Vector3(0f, 0.62f, 0f), ctx.Solid, true);

            // Gateway in: the ice tunnel.
            GameObject gatewayPrefab = BuildTunnelGateway(ctx, ground, tunnel);
            var gateway = WorldBuildContext.GetOrCreate<GatewayDefinition>(Folder + "/Gateway_ToSnow.asset");
            gateway.EditorSetup("icetunnel_to_snow", gatewayPrefab, null, theme);
            EditorUtility.SetDirty(gateway);

            // Backdrop and weather.
            Mesh mountains = EdgePalsWorldPrefabs.Save(Mountains(EdgePalsVisualsContent.BackdropPeriod, -40f, 320f), "Snow_Mountains");
            Mesh ribbons = EdgePalsWorldPrefabs.Save(Aurora(), "Snow_Aurora");
            GameObject backdrop = EdgePalsWorldPrefabs.SavePrefab("Backdrop_Snow", root =>
            {
                EdgePalsWorldPrefabs.AddPart(root, "Mountains", mountains, ctx.Hills, false);
                EdgePalsWorldPrefabs.AddPart(root, "Aurora", ribbons, aurora, false);
                root.AddComponent<WorldBackdrop>().Configure(theme);
            });
            GameObject weather = EdgePalsWorldPrefabs.BuildWeather("Weather_Snow", theme, snowflakes, 100, 20f, new Vector2(0.08f, 0.16f),
                Color.white, new Color(0.9f, 0.92f, 1f, 1f), 0.05f);

            theme.EditorSetup(Id, "Frosty Peaks", palette, props, library, skins, backdrop, weather, null,
                new List<GatewayDefinition> { gateway }, "music_snow", "amb_snow_wind");
            EditorUtility.SetDirty(theme);
            return theme;
        }

        // -----------------------------------------------------------------
        // Segment pieces
        // -----------------------------------------------------------------

        /// <summary>A wooden fence with snow on the posts and rails.</summary>
        private static void AddFence(EdgePalsMeshBuilder b, float x)
        {
            for (float z = 1.5f; z < EdgePalsWorldMeshes.SegmentLength; z += 3f)
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.32f, z)), new Vector3(0.14f, 0.64f, 0.14f), 0f, 0, Wood, 10f);
                b.Sphere(Matrix4x4.Translate(new Vector3(x, 0.66f, z)), new Vector3(0.12f, 0.07f, 0.12f), 5, 2, Snow);
            }

            const float length = EdgePalsWorldMeshes.SegmentLength;
            b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.48f, length * 0.5f)), new Vector3(0.07f, 0.09f, length), 0f, 0, WoodDark, 2.5f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.54f, length * 0.5f)), new Vector3(0.1f, 0.04f, length), 0f, 0, Snow, 2.5f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.24f, length * 0.5f)), new Vector3(0.07f, 0.09f, length), 0f, 0, WoodDark, 2.5f);
        }

        /// <summary>Tiny sparkle points on the snow (in the glow mesh), so the snow glints.</summary>
        private static void AddGlints(EdgePalsMeshBuilder glow, int seed)
        {
            var random = new System.Random(seed ^ 0x6117);
            for (int i = 0; i < 14; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * (WorldGround.TrackEdge + 0.8f + (float)random.NextDouble() * 9f);
                float z = (float)random.NextDouble() * EdgePalsWorldMeshes.SegmentLength;
                float y = WorldGround.Height(GroundProfile.MeadowVerge, x, z) + 0.03f;
                glow.Sphere(Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, i * 37f, 0f), Vector3.one), new Vector3(0.07f, 0.05f, 0.07f), 4, 2,
                    i % 3 == 0 ? Ice : Color.white);
            }
        }

        // -----------------------------------------------------------------
        // Props
        // -----------------------------------------------------------------

        private static Mesh PineTree(float height)
        {
            var b = new EdgePalsMeshBuilder();
            float s = height / 4.2f;
            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 0.35f * s, 0f)), 0.18f * s, 0.7f * s, 6, Wood);
            for (int tier = 0; tier < 3; tier++)
            {
                float radius = (1.35f - tier * 0.35f) * s;
                float y = (0.6f + tier * 1.05f) * s;
                float h = 1.5f * s;
                b.Cylinder(Matrix4x4.Translate(new Vector3(0f, y + h * 0.5f, 0f)), radius, h, 7, tier % 2 == 0 ? Pine : PineDark, 0f, false, 0.05f * s);
                b.Cylinder(Matrix4x4.Translate(new Vector3(0f, y + h * 0.78f, 0f)), radius * 0.48f, h * 0.42f, 7, Snow, 0f, false, 0.04f * s);
            }

            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 4.0f * s, 0f)), Vector3.one * 0.16f * s, 6, 3, Snow);
            return b.ToMesh("Prop_SnowPine", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A smiling snowman with a coral scarf, carrot nose and lavender hat. Faces +Z (turned to face the track).</summary>
        private static Mesh Snowman()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.42f, 0f)), Vector3.one * 0.45f, 9, 5, Snow);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 1.02f, 0f)), Vector3.one * 0.33f, 9, 5, Snow);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 1.52f, 0f)), Vector3.one * 0.25f, 9, 5, Snow);
            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 1.3f, 0f)), 0.27f, 0.1f, 12, Coral);
            b.RoundedBox(Matrix4x4.TRS(new Vector3(0.12f, 1.12f, 0.24f), Quaternion.Euler(0f, 0f, -15f), Vector3.one), new Vector3(0.1f, 0.3f, 0.04f), 0.02f, 1, Coral, 10f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 1.5f, 0.31f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), 0.045f, 0.18f, 6, new Color(1f, 0.6f, 0.3f), 0f, true, 0.01f);
            EdgePalsWorldMeshes.Face(b, new Vector3(0f, 1.56f, 0.23f), 0.75f, new Color(1f, 0.7f, 0.75f), 1f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 1.72f, 0f)), new Vector3(0.24f, 0.16f, 0.24f), 10, 5, Lavender);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 1.9f, 0f)), Vector3.one * 0.07f, 6, 3, Snow);
            for (int i = 0; i < 3; i++)
            {
                b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.86f + i * 0.13f, 0.31f)), Vector3.one * 0.035f, 5, 3, Ink);
            }

            EdgePalsWorldMeshes.Tube(b, new Vector3(-0.3f, 1.05f, 0f), new Vector3(-0.68f, 1.32f, 0.05f), 0.03f, WoodDark);
            EdgePalsWorldMeshes.Tube(b, new Vector3(0.3f, 1.05f, 0f), new Vector3(0.68f, 1.3f, 0.05f), 0.03f, WoodDark);
            return b.ToMesh("Prop_Snowman", EdgePalsWorldMeshes.Pad);
        }

        private static Mesh SnowRock()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.3f, 0f)), new Vector3(0.7f, 0.45f, 0.6f), 8, 4, Lavender);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.6f, 0f)), new Vector3(0.6f, 0.22f, 0.5f), 8, 3, Snow);
            return b.ToMesh("Prop_SnowRock", EdgePalsWorldMeshes.Pad);
        }

        private static Mesh SnowBush()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.3f, 0f)), new Vector3(0.5f, 0.38f, 0.45f), 8, 4, Snow);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.38f, 0.22f, 0.1f)), new Vector3(0.32f, 0.26f, 0.3f), 8, 4, SnowShade);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.1f, 0.5f, 0.3f)), Vector3.one * 0.06f, 5, 3, Coral);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.15f, 0.52f, 0.28f)), Vector3.one * 0.06f, 5, 3, Coral);
            return b.ToMesh("Prop_SnowBush", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A cluster of soft-tipped ice crystals (glow mesh).</summary>
        private static Mesh IceCrystal()
        {
            var b = new EdgePalsMeshBuilder();
            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 0.55f, 0f)), 0.18f, 1.1f, 6, Ice, 0f, true, 0.07f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0.22f, 0.35f, 0.05f), Quaternion.Euler(0f, 0f, -22f), Vector3.one), 0.13f, 0.7f, 6, IceDeep, 0f, true, 0.05f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(-0.2f, 0.3f, -0.05f), Quaternion.Euler(10f, 0f, 25f), Vector3.one), 0.12f, 0.6f, 6, Lavender, 0f, true, 0.05f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.05f, 0f)), new Vector3(0.45f, 0.1f, 0.4f), 8, 3, Snow);
            return b.ToMesh("Prop_IceCrystal", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A cosy log cabin with a snowy roof and chimney. The windows are a separate glowing mesh.</summary>
        private static Mesh Cabin(out Mesh windows)
        {
            var b = new EdgePalsMeshBuilder();
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 1.1f, 0f)), new Vector3(3.2f, 2.2f, 2.6f), 0.12f, 1, Wood, 10f);
            for (int i = 0; i < 5; i++)
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.25f + i * 0.45f, 1.31f)), new Vector3(3.25f, 0.08f, 0.04f), 0f, 0, WoodDark, 10f);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                b.RoundedBox(Matrix4x4.TRS(new Vector3(side * 0.85f, 2.75f, 0f), Quaternion.Euler(0f, 0f, side * -32f), Vector3.one),
                    new Vector3(2.1f, 0.25f, 3.0f), 0.08f, 1, WoodDark, 10f);
                b.RoundedBox(Matrix4x4.TRS(new Vector3(side * 0.9f, 2.92f, 0f), Quaternion.Euler(0f, 0f, side * -32f), Vector3.one),
                    new Vector3(2.15f, 0.22f, 3.1f), 0.1f, 1, Snow, 10f);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(0.9f, 3.4f, -0.4f)), new Vector3(0.4f, 0.9f, 0.4f), 0.05f, 1, new Color(0.8f, 0.55f, 0.5f), 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.6f, 1.33f)), new Vector3(0.7f, 1.2f, 0.06f), 0.05f, 1, Coral, 10f);

            var w = new EdgePalsMeshBuilder();
            foreach (float x in new[] { -1.0f, 1.0f })
            {
                w.RoundedBox(Matrix4x4.Translate(new Vector3(x, 1.25f, 1.33f)), new Vector3(0.6f, 0.55f, 0.06f), 0.05f, 1, Warm, 10f);
            }

            windows = w.ToMesh("Prop_Cabin_Windows", EdgePalsWorldMeshes.Pad);
            return b.ToMesh("Prop_Cabin", EdgePalsWorldMeshes.Pad);
        }

        // -----------------------------------------------------------------
        // Obstacle skins (each fits its validated collider)
        // -----------------------------------------------------------------

        /// <summary>Jump: a soft snow ridge across the lane, up to 0.7m. Collider 2.1 x 1.1 x 0.7.</summary>
        private static Mesh SnowRidge()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.2f, 0f)), new Vector3(1.0f, 0.5f, 0.34f), 14, 7, Snow);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.55f, 0.25f, -0.08f)), new Vector3(0.42f, 0.32f, 0.28f), 10, 5, SnowShade);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.5f, 0.3f, 0.06f)), new Vector3(0.38f, 0.3f, 0.26f), 10, 5, Snow);
            for (int i = 0; i < 5; i++)
            {
                b.Sphere(Matrix4x4.Translate(new Vector3(-0.6f + i * 0.3f, 0.62f - Mathf.Abs(i - 2) * 0.06f, -0.2f)), Vector3.one * 0.035f, 4, 2, Ice);
            }

            return b.ToMesh("Obstacle_SnowRidge", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Slide: two ice pillars and a snowy beam with rounded icicles. Clear below 1.05m.</summary>
        private static Mesh IcicleArch()
        {
            var b = new EdgePalsMeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 1.05f, 1.15f, 0f)), new Vector3(0.38f, 2.3f, 0.42f), 0.16f, 1, Ice, 10f);
                b.Sphere(Matrix4x4.Translate(new Vector3(side * 1.05f, 2.35f, 0f)), new Vector3(0.28f, 0.14f, 0.28f), 8, 4, Snow);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 2.2f, 0f)), new Vector3(2.6f, 0.36f, 0.46f), 0.15f, 1, IceDeep, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 2.43f, 0f)), new Vector3(2.7f, 0.16f, 0.5f), 0.08f, 1, Snow, 10f);

            // Icicles: capsules (rounded ends) from the beam down to no lower than 1.2m.
            for (int i = 0; i < 8; i++)
            {
                float x = -0.84f + i * 0.24f;
                float length = 0.35f + ((i * 5) % 3) * 0.2f;
                float bottom = 2.02f - length;
                b.Capsule(Matrix4x4.Translate(new Vector3(x, bottom + length * 0.5f, 0f)), 0.07f, length, 6, 3, i % 2 == 0 ? Ice : Color.white);
            }

            return b.ToMesh("Obstacle_IcicleArch", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Change lane: a glassy rounded ice block with a snow cap. Fits the 1.8m cube.</summary>
        private static Mesh IceBlock()
        {
            var b = new EdgePalsMeshBuilder();
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.8f, 0f)), new Vector3(1.6f, 1.6f, 1.6f), 0.28f, 2, Ice, 10f);
            b.RoundedBox(Matrix4x4.TRS(new Vector3(-0.3f, 0.95f, -0.81f), Quaternion.Euler(0f, 0f, 35f), Vector3.one), new Vector3(0.12f, 0.9f, 0.02f), 0f, 0, Color.white, 10f);
            b.RoundedBox(Matrix4x4.TRS(new Vector3(-0.08f, 0.85f, -0.81f), Quaternion.Euler(0f, 0f, 35f), Vector3.one), new Vector3(0.06f, 0.6f, 0.02f), 0f, 0, Color.white, 10f);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 1.62f, 0f)), new Vector3(0.78f, 0.16f, 0.78f), 12, 5, Snow);
            return b.ToMesh("Obstacle_IceBlock", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Timing: a big rolling snowball, centred on its origin.</summary>
        private static Mesh Snowball()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.identity, Vector3.one * 0.6f, 14, 8, Snow);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.35f, 0.3f, -0.3f)), Vector3.one * 0.18f, 8, 4, SnowShade);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.3f, -0.25f, 0.35f)), Vector3.one * 0.16f, 8, 4, SnowShade);
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.45f, 0.3f)), Vector3.one * 0.12f, 6, 3, Ice);
            return b.ToMesh("Obstacle_Snowball", new Vector3(0.5f, 20f, 0.5f));
        }

        // -----------------------------------------------------------------
        // Gateway, backdrop
        // -----------------------------------------------------------------

        /// <summary>A glowing ice tunnel over the track, an icicle-fringed entrance and a snowflake sign.</summary>
        private static GameObject BuildTunnelGateway(WorldBuildContext ctx, Mesh ground, Material tunnelMaterial)
        {
            var inner = new EdgePalsMeshBuilder();
            var outer = new EdgePalsMeshBuilder();
            const float z0 = 6f;
            const float z1 = 24f;
            EdgePalsWorldMeshes.Tunnel(inner, outer, 6.2f, z0, z1, Ice, new Color(0.82f, 0.94f, 1f), Snow);
            EdgePalsWorldMeshes.AddVerges(outer, Snow, new Color(0.93f, 0.95f, 1f), SnowShade);

            // Entrance and exit rims with soft icicles, and the sign.
            foreach (float z in new[] { z0, z1 })
            {
                for (int i = 0; i <= 12; i++)
                {
                    float a = Mathf.PI * i / 12f;
                    var p = new Vector3(Mathf.Cos(a) * 6.5f, Mathf.Sin(a) * 6.5f * 0.9f, z);
                    outer.Sphere(Matrix4x4.Translate(p), Vector3.one * 0.55f, 8, 4, Snow);
                    if (z == z0 && i > 1 && i < 11)
                    {
                        inner.Capsule(Matrix4x4.Translate(p + new Vector3(0f, -0.6f, -0.2f)), 0.1f, 0.6f, 6, 3, Ice);
                    }
                }
            }

            EdgePalsWorldMeshes.Sign(outer, 6.9f, z0 - 0.4f, IceDeep);
            Snowflake(outer, new Vector3(0f, 6.9f, z0 - 0.72f));

            Mesh innerMesh = EdgePalsWorldPrefabs.Save(inner.ToMesh("Gateway_IceTunnel_Inner", EdgePalsWorldMeshes.Pad), "Gateway_IceTunnel_Inner");
            Mesh outerMesh = EdgePalsWorldPrefabs.Save(outer.ToMesh("Gateway_IceTunnel", EdgePalsWorldMeshes.Pad), "Gateway_IceTunnel");
            return EdgePalsWorldPrefabs.BuildGateway("Gateway_ToSnow", "Ice Tunnel to Frosty Peaks", ctx.Config, ctx.Coin, root =>
            {
                EdgePalsWorldPrefabs.AddPart(root, "Ground", ground, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.GroundMaterial), true);
                EdgePalsWorldPrefabs.AddPart(root, "Tunnel", outerMesh, ctx.Solid, true);
                EdgePalsWorldPrefabs.AddPart(root, "TunnelInside", innerMesh, tunnelMaterial, false);
            });
        }

        /// <summary>Frosty Peaks' icon: a six-armed snowflake.</summary>
        private static void Snowflake(EdgePalsMeshBuilder b, Vector3 centre)
        {
            for (int i = 0; i < 6; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, i * 60f);
                b.RoundedBox(Matrix4x4.TRS(centre + turn * new Vector3(0f, 0.35f, 0f), turn, Vector3.one), new Vector3(0.1f, 0.7f, 0.06f), 0.04f, 1, IceDeep, 10f);
                b.Sphere(Matrix4x4.Translate(centre + turn * new Vector3(0f, 0.72f, 0f)), new Vector3(0.1f, 0.1f, 0.05f), 6, 3, Ice);
            }

            b.Sphere(Matrix4x4.Translate(centre), new Vector3(0.16f, 0.16f, 0.06f), 8, 4, Color.white);
        }

        /// <summary>Snowy mountains and pine slopes on both sides, repeating every period.</summary>
        private static Mesh Mountains(float period, float zStart, float zEnd)
        {
            var b = new EdgePalsMeshBuilder();
            int copies = Mathf.CeilToInt((zEnd - zStart) / period);
            var random = new System.Random(311);
            float[] offsets = new float[8];
            float[] heights = new float[8];
            float[] xs = new float[8];
            for (int i = 0; i < 8; i++)
            {
                offsets[i] = (i + (float)random.NextDouble() * 0.6f) * period / 8f;
                heights[i] = 24f + (float)random.NextDouble() * 18f;
                xs[i] = 50f + (float)random.NextDouble() * 30f;
            }

            for (int copy = 0; copy < copies; copy++)
            {
                for (int i = 0; i < 8; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    float z = zStart + copy * period + offsets[i];
                    float h = heights[i];
                    var basePoint = new Vector3(side * xs[i], -2f, z);
                    b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, h * 0.5f, 0f)), h * 0.55f, h, 8, Lavender, 0f, false, h * 0.06f);
                    b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, h * 0.8f, 0f)), h * 0.24f, h * 0.42f, 8, Snow, 0f, false, h * 0.03f);
                    b.Sphere(Matrix4x4.Translate(basePoint + new Vector3(0f, h * 0.99f, 0f)), Vector3.one * h * 0.05f, 6, 3, Snow);

                    // A row of dark pines at the foot of the slopes.
                    for (int t = 0; t < 3; t++)
                    {
                        var p = new Vector3(side * (30f + t * 4f), 0f, z + t * 3.5f - 5f);
                        b.Cylinder(Matrix4x4.Translate(p + new Vector3(0f, 3f, 0f)), 1.6f, 6f, 6, PineDark, 0f, false, 0.1f);
                    }
                }
            }

            return b.ToMesh("Snow_Mountains", new Vector3(5f, 60f, 5f));
        }

        /// <summary>Soft aurora curtains high in the sky ahead (EdgePals/Ribbon, vertex-coloured mint to lavender).</summary>
        private static Mesh Aurora()
        {
            var b = new EdgePalsMeshBuilder();
            Color[] tints = { new Color(0.55f, 1f, 0.8f, 0.8f), new Color(0.75f, 0.65f, 1f, 0.7f), new Color(0.55f, 0.85f, 1f, 0.7f) };
            for (int band = 0; band < 3; band++)
            {
                float zBase = 55f + band * 12f;
                float yBase = 26f + band * 3f;
                const int columns = 16;
                int start = b.VertexCount;
                for (int c = 0; c <= columns; c++)
                {
                    float u = c / (float)columns;
                    float x = Mathf.Lerp(-70f, 70f, u);
                    float z = zBase + Mathf.Sin(u * Mathf.PI * 3f + band) * 6f;
                    Color tint = tints[band];
                    b.AddVertex(new Vector3(x, yBase, z), Vector3.back, tint, new Vector2(u, 0f));
                    b.AddVertex(new Vector3(x, yBase + 9f, z + 2f), Vector3.back, tint, new Vector2(u, 1f));
                }

                for (int c = 0; c < columns; c++)
                {
                    int a = start + c * 2;
                    b.AddTriangleRaw(a, a + 1, a + 3);
                    b.AddTriangleRaw(a, a + 3, a + 2);
                }
            }

            return b.ToMesh("Snow_Aurora", new Vector3(5f, 60f, 5f));
        }
    }
}
