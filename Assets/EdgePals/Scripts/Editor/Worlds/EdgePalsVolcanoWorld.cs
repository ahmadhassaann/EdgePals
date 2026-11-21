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
    /// Glow Volcano (P07): warm, magical, never threatening. The path is a raised causeway of warm
    /// rounded rock with glowing lava channels below and beside it (never on it), soft glowing
    /// crystals, steam puffs and a friendly glowing volcano in the distance. Obstacles: rock step,
    /// crystal archway, basalt block, a smiling bouncing ember-rock. Gateway in: a warm crystal cave.
    /// </summary>
    internal static class EdgePalsVolcanoWorld
    {
        public const string Id = "volcano";
        private const string World = "Volcano";
        private const string Folder = EdgePalsWorldContent.WorldsFolder;

        private static readonly Color RockWarm = new Color(0.82f, 0.54f, 0.44f);
        private static readonly Color RockLight = new Color(0.92f, 0.66f, 0.52f);
        private static readonly Color RockDark = new Color(0.66f, 0.42f, 0.40f);
        private static readonly Color Basalt = new Color(0.58f, 0.44f, 0.56f);
        private static readonly Color BasaltLight = new Color(0.70f, 0.55f, 0.68f);
        private static readonly Color CrystalPink = new Color(1.00f, 0.58f, 0.86f);
        private static readonly Color CrystalViolet = new Color(0.76f, 0.58f, 1.00f);
        private static readonly Color CrystalAmber = new Color(1.00f, 0.76f, 0.36f);
        private static readonly Color Ember = new Color(1.00f, 0.62f, 0.36f);
        private static readonly Color Steam = new Color(1.00f, 0.97f, 0.96f);
        private static readonly Color Coral = EdgePalsWorldMeshes.Coral;

        public static WorldTheme Build(WorldBuildContext ctx, WorldTheme theme)
        {
            WorldPalette palette = WorldBuildContext.Palette(Folder + "/Palette_Volcano.asset", p => p.EditorSetup(
                new Color(0.56f, 0.40f, 0.78f), new Color(1.00f, 0.68f, 0.58f), new Color(0.96f, 0.58f, 0.48f),
                new Color(1.00f, 0.70f, 0.60f), 35f, 125f, 0.95f,
                new Color(1.00f, 0.86f, 0.72f), 1.05f, 40f, 20f,
                new Color(1.00f, 0.84f, 0.82f), new Color(1.00f, 0.66f, 0.48f), new Color(1.00f, 0.82f, 0.62f),
                new[] { Coral, new Color(1f, 0.6f, 0.25f), new Color(0.85f, 0.35f, 0.75f), CrystalAmber }, 0.0016f));

            Material lava = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Lava", "EdgePals/ToonWater", m =>
            {
                m.SetColor("_ShallowColor", new Color(1.00f, 0.74f, 0.34f));
                m.SetColor("_DeepColor", new Color(1.00f, 0.44f, 0.34f));
                m.SetColor("_FoamColor", new Color(1.00f, 0.93f, 0.58f));
                m.SetVector("_FlowDirection", new Vector4(0f, -1f, 0f, 0f));
                m.SetFloat("_FlowSpeed", 0.3f);
                m.SetFloat("_WaveScale", 0.25f);
                m.SetFloat("_HighlightStrength", 0.9f);
            });
            Material crystalGlow = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Glow_Crystal", "EdgePals/ToonGlow", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetColor("_BaseColor", Color.white);
                m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.9f));
                m.SetFloat("_EmissionStrength", 0.55f);
                m.SetFloat("_PulseSpeed", 1.6f);
                m.SetFloat("_PulseAmount", 0.35f);
            });
            Material caveGlow = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Glow_Cave", "EdgePals/ToonGlow", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.42f));
                m.SetFloat("_EmissionStrength", 0.45f);
                m.SetFloat("_PulseSpeed", 1f);
                m.SetFloat("_PulseAmount", 0.15f);
            });
            Material sparks = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Spark", "EdgePals/Particle", m =>
            {
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Softness", 0.5f);
            });

            GameObject boulder = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_WarmBoulder", Boulder(), ctx.Solid);
            GameObject spire = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_RockSpire", RockSpire(), ctx.Solid);
            GameObject crystals = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_GlowCrystals", CrystalCluster(1f), crystalGlow);
            GameObject steam = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_SteamPuff", SteamPuff(), ctx.Solid);
            GameObject bigCrystal = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_BigCrystal", CrystalCluster(2.4f), crystalGlow);
            var glowPrefabs = new HashSet<GameObject> { crystals };

            float shore = WorldGround.ChannelNearShore - WorldGround.TrackEdge;
            float far = WorldGround.ChannelFarShore - WorldGround.TrackEdge;
            var props = WorldBuildContext.GetOrCreate<PropSet>(Folder + "/PropSet_Volcano.asset");
            props.SetEntries(new List<PropEntry>
            {
                WorldBuildContext.Baked(boulder, PropSide.Both, 1.0f, far + 0.5f, far + 12f, 1.2f),
                WorldBuildContext.Baked(spire, PropSide.Both, 0.5f, far + 2f, far + 14f, 1.4f),
                WorldBuildContext.Baked(crystals, PropSide.Both, 0.8f, 0.3f, shore - 0.6f, 0.5f),
                WorldBuildContext.Baked(crystals, PropSide.Both, 0.6f, far + 0.5f, far + 8f, 0.7f),
                WorldBuildContext.Baked(steam, PropSide.Both, 0.6f, shore + 1.5f, far - 1.5f, 1.0f),
                WorldBuildContext.Hero(bigCrystal, PropSide.Both, far + 2f, far + 5f, 2.5f)
            });
            props.SetLayout(7, 1, false, GroundProfile.ChannelBothSides);
            EditorUtility.SetDirty(props);

            TrackConfig config = ctx.Config;
            Mesh ground = EdgePalsWorldPrefabs.Save(EdgePalsWorldMeshes.Ground(config.LaneCount, config.LaneWidth, 0.75f,
                new Color(0.92f, 0.70f, 0.57f), new Color(0.88f, 0.66f, 0.54f), new Color(1.00f, 0.86f, 0.52f), RockLight, "Volcano_Ground"), "Volcano_Ground");
            Mesh lavaStrips = EdgePalsWorldPrefabs.Save(LavaChannels(), "Volcano_Lava");
            List<SegmentEntry> segments = EdgePalsWorldPrefabs.BuildWorldSegments(ctx.MeadowLibrary, World, (root, dressing, segmentName, seed) =>
            {
                EdgePalsWorldPrefabs.SetGround(root, ground);
                var solid = new EdgePalsMeshBuilder();
                var glow = new EdgePalsMeshBuilder();
                AddBanks(solid);
                AddRockWall(solid, -WorldGround.TrackEdge);
                AddRockWall(solid, WorldGround.TrackEdge);
                EdgePalsWorldMeshes.BakeProps(props, seed, solid, solid, glow, glowPrefabs);
                WorldBuildContext.AddDressingPart(dressing, "Solid", solid, World, segmentName, ctx.Solid, true);
                WorldBuildContext.AddDressingPart(dressing, "Glow", glow, World, segmentName, crystalGlow, false);
                EdgePalsWorldPrefabs.AddPart(dressing, "Lava", lavaStrips, lava, false);
            });
            TrackSegmentLibrary library = WorldBuildContext.Library(Folder + "/TrackSegmentLibrary_Volcano.asset", segments);

            var skins = new List<ObstacleSkin>();
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.SmallBarrier, "SmallBarrier", RockStep(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.LowTunnel, "LowTunnel", CrystalArch(), Vector3.zero, crystalGlow, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.Crate, "Crate", BasaltBlock(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.MovingSoftObstacle, "BouncyToy", EmberRock(), new Vector3(0f, 0.62f, 0f), ctx.Solid, false);

            GameObject gatewayPrefab = BuildCave(ctx, ground, caveGlow, lava, lavaStrips);
            var gateway = WorldBuildContext.GetOrCreate<GatewayDefinition>(Folder + "/Gateway_ToVolcano.asset");
            gateway.EditorSetup("crystalcave_to_volcano", gatewayPrefab, null, theme);
            EditorUtility.SetDirty(gateway);

            Mesh ridges = EdgePalsWorldPrefabs.Save(Ridges(EdgePalsVisualsContent.BackdropPeriod, -40f, 320f, out Mesh craterGlow), "Volcano_Ridges");
            craterGlow = EdgePalsWorldPrefabs.Save(craterGlow, "Volcano_CraterGlow");
            Material craterMaterial = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Glow_Crater", "EdgePals/ToonGlow", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.3f));
                m.SetFloat("_EmissionStrength", 0.8f);
                m.SetFloat("_PulseSpeed", 0.8f);
                m.SetFloat("_PulseAmount", 0.25f);
            });
            GameObject backdrop = EdgePalsWorldPrefabs.SavePrefab("Backdrop_Volcano", root =>
            {
                EdgePalsWorldPrefabs.AddPart(root, "Ridges", ridges, ctx.Hills, false);
                EdgePalsWorldPrefabs.AddPart(root, "CraterGlow", craterGlow, craterMaterial, false);
                root.AddComponent<WorldBackdrop>().Configure(theme);
            });

            // Slow warm sparks floating up, like friendly fireflies.
            GameObject weather = EdgePalsWorldPrefabs.BuildWeather("Weather_Volcano", theme, sparks, 60, 10f, new Vector2(0.06f, 0.12f),
                new Color(1f, 0.78f, 0.42f, 1f), new Color(1f, 0.6f, 0.82f, 1f), -0.03f);

            theme.EditorSetup(Id, "Glow Volcano", palette, props, library, skins, backdrop, weather, null,
                new List<GatewayDefinition> { gateway }, "music_volcano", "amb_volcano_bubbles");
            EditorUtility.SetDirty(theme);
            return theme;
        }

        // -----------------------------------------------------------------
        // Segment pieces
        // -----------------------------------------------------------------

        /// <summary>The causeway's banks dropping to the channels, and the rocky far banks, on both sides.</summary>
        private static void AddBanks(EdgePalsMeshBuilder b)
        {
            float e = WorldGround.TrackEdge;
            float[] near = { e, WorldGround.ChannelNearShore - 0.9f, WorldGround.ChannelNearShore + 0.5f };
            Color[] nearColors = { RockLight, RockWarm, RockDark };
            float f = WorldGround.ChannelFarShore - 0.5f;
            float[] farXs = { f, f + 2f, f + 5f, f + 10f, f + 18f, f + 30f };
            Color[] farColors = { RockDark, RockWarm, RockWarm, RockLight, RockLight, RockWarm };
            foreach (float side in new[] { -1f, 1f })
            {
                EdgePalsWorldMeshes.AddSide(b, GroundProfile.ChannelBothSides, side, near, nearColors);
                EdgePalsWorldMeshes.AddSide(b, GroundProfile.ChannelBothSides, side, farXs, farColors);
            }
        }

        /// <summary>A low rounded rock wall with bumps, along one edge of the causeway.</summary>
        private static void AddRockWall(EdgePalsMeshBuilder b, float x)
        {
            const float length = EdgePalsWorldMeshes.SegmentLength;
            b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.2f, length * 0.5f)), new Vector3(0.36f, 0.4f, length), 0.12f, 1, Basalt, 3f);
            for (float z = 1.5f; z < length; z += 3f)
            {
                b.Sphere(Matrix4x4.Translate(new Vector3(x, 0.42f, z)), new Vector3(0.24f, 0.16f, 0.3f), 6, 3, BasaltLight);
            }
        }

        /// <summary>Glowing lava in both channels, beside and well below the path.</summary>
        private static Mesh LavaChannels()
        {
            var b = new EdgePalsMeshBuilder();
            AddChannel(b, WorldGround.ChannelNearShore - 0.6f, WorldGround.ChannelFarShore + 0.6f);
            AddChannel(b, -WorldGround.ChannelFarShore - 0.6f, -WorldGround.ChannelNearShore + 0.6f);
            return b.ToMesh("Volcano_Lava", EdgePalsWorldMeshes.Pad);
        }

        private static void AddChannel(EdgePalsMeshBuilder b, float x0, float x1)
        {
            float[] xs = { x0, x0 + 0.8f, (x0 + x1) * 0.5f, x1 - 0.8f, x1 };
            const int rows = 12;
            int start = b.VertexCount;
            for (int row = 0; row <= rows; row++)
            {
                float z = EdgePalsWorldMeshes.SegmentLength * row / rows;
                for (int c = 0; c < xs.Length; c++)
                {
                    Color color = Color.white;
                    color.a = c == 0 || c == xs.Length - 1 ? 1f : c == 1 || c == xs.Length - 2 ? 0.4f : 0f;
                    b.AddVertex(new Vector3(xs[c], WorldGround.ChannelLevel + 0.02f, z), Vector3.up, color, new Vector2(xs[c], z));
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
        // Props
        // -----------------------------------------------------------------

        private static Mesh Boulder()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.45f, 0f)), new Vector3(0.9f, 0.65f, 0.8f), 8, 4, RockWarm);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.6f, 0.3f, 0.3f)), new Vector3(0.45f, 0.38f, 0.42f), 8, 4, RockLight);
            return b.ToMesh("Prop_WarmBoulder", EdgePalsWorldMeshes.Pad);
        }

        private static Mesh RockSpire()
        {
            var b = new EdgePalsMeshBuilder();
            for (int i = 0; i < 4; i++)
            {
                float r = 0.9f - i * 0.18f;
                b.Sphere(Matrix4x4.Translate(new Vector3(Mathf.Sin(i) * 0.15f, 0.5f + i * 0.85f, 0f)), new Vector3(r, 0.55f, r), 7, 4,
                    i % 2 == 0 ? RockWarm : RockDark);
            }

            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 3.4f, 0f)), Vector3.one * 0.18f, 6, 3, CrystalAmber);
            return b.ToMesh("Prop_RockSpire", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A cluster of soft-tipped glowing crystals in pink, violet and amber (glow material).</summary>
        private static Mesh CrystalCluster(float scale)
        {
            var b = new EdgePalsMeshBuilder();
            Color[] colors = { CrystalPink, CrystalViolet, CrystalAmber, CrystalPink };
            float[] tilt = { 0f, -24f, 20f, 8f };
            float[] yaw = { 0f, 40f, 160f, 260f };
            for (int i = 0; i < 4; i++)
            {
                float h = (i == 0 ? 1.1f : 0.65f) * scale;
                Quaternion rotation = Quaternion.Euler(0f, yaw[i], 0f) * Quaternion.Euler(tilt[i], 0f, 0f);
                Vector3 basePoint = Quaternion.Euler(0f, yaw[i], 0f) * new Vector3(0f, 0f, i == 0 ? 0f : 0.15f * scale);
                b.Cylinder(Matrix4x4.TRS(basePoint + rotation * new Vector3(0f, h * 0.5f, 0f), rotation, Vector3.one), 0.16f * scale, h, 6,
                    colors[i], 0f, true, 0.07f * scale);
            }

            b.Sphere(Matrix4x4.Translate(Vector3.zero), new Vector3(0.4f, 0.12f, 0.35f) * scale, 8, 3, RockDark);
            return b.ToMesh("Prop_GlowCrystals", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A soft puff of steam floating over the lava.</summary>
        private static Mesh SteamPuff()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.9f, 0f)), new Vector3(0.6f, 0.45f, 0.55f), 8, 5, Steam);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.45f, 1.25f, 0.1f)), new Vector3(0.4f, 0.32f, 0.38f), 8, 4, Steam);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.35f, 1.4f, -0.1f)), new Vector3(0.32f, 0.26f, 0.3f), 8, 4, Steam);
            return b.ToMesh("Prop_SteamPuff", EdgePalsWorldMeshes.Pad);
        }

        // -----------------------------------------------------------------
        // Obstacle skins (each fits its validated collider)
        // -----------------------------------------------------------------

        /// <summary>Jump: a low rounded rock step across the lane with little amber crystals. Up to 0.75m.</summary>
        private static Mesh RockStep()
        {
            var b = new EdgePalsMeshBuilder();
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.3f, 0f)), new Vector3(2.0f, 0.6f, 0.6f), 0.24f, 2, RockWarm, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.6f, 0f)), new Vector3(1.7f, 0.14f, 0.45f), 0.06f, 1, RockLight, 10f);
            b.Cylinder(Matrix4x4.Translate(new Vector3(-0.6f, 0.72f, 0f)), 0.06f, 0.18f, 6, CrystalAmber, 0f, true, 0.02f);
            b.Cylinder(Matrix4x4.Translate(new Vector3(0.55f, 0.72f, 0.05f)), 0.05f, 0.15f, 6, CrystalPink, 0f, true, 0.02f);
            return b.ToMesh("Obstacle_RockStep", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Slide: a glowing crystal archway (glow material). Crystal tips stay above 1.2m: clear below 1.05m.</summary>
        private static Mesh CrystalArch()
        {
            var b = new EdgePalsMeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                b.Cylinder(Matrix4x4.Translate(new Vector3(side * 1.05f, 1.15f, 0f)), 0.24f, 2.3f, 6, CrystalViolet, 0f, true, 0.12f);
                b.Cylinder(Matrix4x4.TRS(new Vector3(side * 1.2f, 0.6f, 0.1f), Quaternion.Euler(0f, 0f, side * -18f), Vector3.one), 0.13f, 1.0f, 6, CrystalPink, 0f, true, 0.05f);
                b.Sphere(Matrix4x4.Translate(new Vector3(side * 1.05f, 0.1f, 0f)), new Vector3(0.4f, 0.16f, 0.4f), 8, 3, RockDark);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 2.25f, 0f)), new Vector3(2.6f, 0.36f, 0.42f), 0.15f, 1, RockWarm, 10f);
            for (int i = 0; i < 7; i++)
            {
                float x = -0.75f + i * 0.25f;
                float length = 0.45f + (i % 3) * 0.2f;
                Color c = i % 3 == 0 ? CrystalPink : i % 3 == 1 ? CrystalAmber : CrystalViolet;
                b.Cylinder(Matrix4x4.TRS(new Vector3(x, 2.07f - length * 0.5f, 0f), Quaternion.Euler(180f, 0f, 0f), Vector3.one),
                    0.09f, length, 6, c, 0f, true, 0.04f);
            }

            return b.ToMesh("Obstacle_CrystalArch", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Change lane: a cluster of rounded basalt columns with an amber crystal. Fits the 1.8m cube.</summary>
        private static Mesh BasaltBlock()
        {
            var b = new EdgePalsMeshBuilder();
            float[] heights = { 1.6f, 1.3f, 1.45f, 1.2f, 1.5f, 1.35f, 1.25f };
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0f, 0.52f);
                b.Cylinder(Matrix4x4.Translate(p + new Vector3(0f, heights[i] * 0.5f, 0f)), 0.3f, heights[i], 6, i % 2 == 0 ? Basalt : BasaltLight);
                b.Cylinder(Matrix4x4.Translate(p + new Vector3(0f, heights[i] + 0.02f, 0f)), 0.26f, 0.04f, 6, BasaltLight);
            }

            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, 1.72f, 0f)), 0.09f, 0.22f, 6, CrystalAmber, 0f, true, 0.03f);
            return b.ToMesh("Obstacle_BasaltBlock", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Timing: a round, smiling ember-rock that bounces across the lanes (no rolling, so the face stays upright).</summary>
        private static Mesh EmberRock()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.identity, new Vector3(0.6f, 0.58f, 0.58f), 14, 8, Ember);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.25f, 0.35f, 0.2f)), new Vector3(0.25f, 0.18f, 0.22f), 8, 4, RockWarm);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.3f, 0.3f, 0.25f)), new Vector3(0.2f, 0.15f, 0.2f), 8, 4, CrystalAmber);
            EdgePalsWorldMeshes.Face(b, new Vector3(0f, 0.05f, -0.57f), 1.3f, new Color(1f, 0.45f, 0.5f));
            return b.ToMesh("Obstacle_EmberRock", new Vector3(0.5f, 20f, 0.5f));
        }

        // -----------------------------------------------------------------
        // Gateway, backdrop
        // -----------------------------------------------------------------

        /// <summary>A warm crystal cave over the causeway: glowing walls, crystal-studded rims, a volcano sign.</summary>
        private static GameObject BuildCave(WorldBuildContext ctx, Mesh ground, Material caveGlow, Material lava, Mesh lavaStrips)
        {
            var inner = new EdgePalsMeshBuilder();
            var outer = new EdgePalsMeshBuilder();
            const float z0 = 6f;
            const float z1 = 24f;
            EdgePalsWorldMeshes.Tunnel(inner, outer, 6.4f, z0, z1, RockLight, new Color(1f, 0.78f, 0.62f), RockWarm);
            AddBanks(outer);
            AddRockWall(outer, -WorldGround.TrackEdge);
            AddRockWall(outer, WorldGround.TrackEdge);
            foreach (float z in new[] { z0, z1 })
            {
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.PI * i / 10f;
                    var p = new Vector3(Mathf.Cos(a) * 6.8f, Mathf.Sin(a) * 6.8f * 0.9f, z);
                    outer.Sphere(Matrix4x4.Translate(p), new Vector3(0.9f, 0.8f, 0.9f), 10, 5, i % 2 == 0 ? RockWarm : RockDark);

                    // Little crystals standing upright on the rim rocks, never pointing in at the racers.
                    if (i % 2 == 1 && z == z0)
                    {
                        Color c = i % 4 == 1 ? CrystalPink : CrystalViolet;
                        inner.Cylinder(Matrix4x4.Translate(p + new Vector3(0f, 0.95f, -0.2f)), 0.16f, 0.6f, 6, c, 0f, true, 0.08f);
                        inner.Cylinder(Matrix4x4.TRS(p + new Vector3(0.22f, 0.8f, -0.2f), Quaternion.Euler(0f, 0f, -20f), Vector3.one), 0.1f, 0.38f, 6, CrystalAmber, 0f, true, 0.05f);
                    }
                }
            }

            EdgePalsWorldMeshes.Sign(outer, 7.3f, z0 - 0.5f, Coral);
            // The icon: a cluster of three soft crystals.
            var icon = new Vector3(0f, 7.0f, z0 - 0.82f);
            outer.RoundedBox(Matrix4x4.Translate(icon + new Vector3(0f, -0.1f, 0f)), new Vector3(0.38f, 0.95f, 0.08f), 0.15f, 2, CrystalViolet, 10f);
            outer.RoundedBox(Matrix4x4.TRS(icon + new Vector3(-0.38f, -0.25f, 0f), Quaternion.Euler(0f, 0f, 22f), Vector3.one), new Vector3(0.28f, 0.6f, 0.08f), 0.12f, 2, CrystalPink, 10f);
            outer.RoundedBox(Matrix4x4.TRS(icon + new Vector3(0.38f, -0.25f, 0f), Quaternion.Euler(0f, 0f, -22f), Vector3.one), new Vector3(0.28f, 0.6f, 0.08f), 0.12f, 2, CrystalAmber, 10f);
            outer.Sphere(Matrix4x4.Translate(icon + new Vector3(-0.08f, 0.15f, -0.05f)), new Vector3(0.05f, 0.12f, 0.02f), 5, 3, Steam);

            Mesh innerMesh = EdgePalsWorldPrefabs.Save(inner.ToMesh("Gateway_Cave_Inner", EdgePalsWorldMeshes.Pad), "Gateway_Cave_Inner");
            Mesh outerMesh = EdgePalsWorldPrefabs.Save(outer.ToMesh("Gateway_Cave", EdgePalsWorldMeshes.Pad), "Gateway_Cave");
            return EdgePalsWorldPrefabs.BuildGateway("Gateway_ToVolcano", "Crystal Cave to Glow Volcano", ctx.Config, ctx.Coin, root =>
            {
                EdgePalsWorldPrefabs.AddPart(root, "Ground", ground, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.GroundMaterial), true);
                EdgePalsWorldPrefabs.AddPart(root, "Cave", outerMesh, ctx.Solid, true);
                EdgePalsWorldPrefabs.AddPart(root, "CaveInside", innerMesh, caveGlow, false);
                EdgePalsWorldPrefabs.AddPart(root, "Lava", lavaStrips, lava, false);
            });
        }

        /// <summary>
        /// Warm rounded ridges on both sides and friendly round-topped volcanoes, repeating every
        /// period. The crater glow is a separate emissive mesh (<paramref name="craterGlow"/>).
        /// </summary>
        private static Mesh Ridges(float period, float zStart, float zEnd, out Mesh craterGlow)
        {
            var b = new EdgePalsMeshBuilder();
            var glow = new EdgePalsMeshBuilder();
            int copies = Mathf.CeilToInt((zEnd - zStart) / period);
            for (int copy = 0; copy < copies; copy++)
            {
                float zBase = zStart + copy * period;
                for (int i = 0; i < 6; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    float z = zBase + i * (period / 6f) + 6f;
                    float h = 8f + (i % 3) * 3f;
                    b.Sphere(Matrix4x4.Translate(new Vector3(side * (34f + (i % 3) * 6f), h * 0.3f, z)), new Vector3(9f, h, 11f), 8, 5,
                        i % 2 == 0 ? RockWarm : RockDark);
                }

                // One friendly volcano per period, alternating sides: a soft cone, a rounded rim, a glowing top.
                float vs = copy % 2 == 0 ? 1f : -1f;
                var basePoint = new Vector3(vs * 75f, -2f, zBase + 60f);
                b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, 14f, 0f)), 30f, 28f, 10, RockWarm, 0f, false, 9f);
                b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, 28.5f, 0f)), 9.5f, 1.6f, 10, RockDark, 0f, false);
                glow.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, 29f, 0f)), 8.6f, 0.6f, 10, CrystalAmber);
                glow.Sphere(Matrix4x4.Translate(basePoint + new Vector3(0f, 30f, 0f)), new Vector3(7f, 1.6f, 7f), 8, 3, Ember);
            }

            craterGlow = glow.ToMesh("Volcano_CraterGlow", new Vector3(5f, 60f, 5f));
            return b.ToMesh("Volcano_Ridges", new Vector3(5f, 60f, 5f));
        }
    }
}
