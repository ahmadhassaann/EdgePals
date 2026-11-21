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
    /// Golden Desert (P07), a sunny toy Ancient Egypt: golden dunes with a heat shimmer on the
    /// distant hills, rounded toy pyramids, palm oases, a smiling cat sphinx, striped canopies and
    /// pots, hot-air balloons. Obstacles: sand pile, paw-glyph archway, sandstone block, tumbling
    /// clay pot. Gateway in: a big sand gate with paw emblems. No mummies, curses, skulls or tombs;
    /// every glyph is an original paw design.
    /// </summary>
    internal static class EdgePalsDesertWorld
    {
        public const string Id = "desert";
        private const string World = "Desert";
        private const string Folder = EdgePalsWorldContent.WorldsFolder;

        private static readonly Color Sand = new Color(1.00f, 0.86f, 0.56f);
        private static readonly Color SandLight = new Color(1.00f, 0.92f, 0.70f);
        private static readonly Color SandDeep = new Color(0.96f, 0.77f, 0.47f);
        private static readonly Color Sandstone = new Color(0.98f, 0.80f, 0.57f);
        private static readonly Color SandstoneDark = new Color(0.86f, 0.64f, 0.44f);
        private static readonly Color Turquoise = new Color(0.30f, 0.80f, 0.80f);
        private static readonly Color Terracotta = new Color(0.93f, 0.56f, 0.40f);
        private static readonly Color Palm = new Color(0.45f, 0.78f, 0.40f);
        private static readonly Color PalmDark = new Color(0.36f, 0.66f, 0.36f);
        private static readonly Color Trunk = new Color(0.76f, 0.56f, 0.36f);
        private static readonly Color Cream = new Color(1.00f, 0.96f, 0.88f);
        private static readonly Color Coral = EdgePalsWorldMeshes.Coral;
        private static readonly Color Sunshine = EdgePalsWorldMeshes.Sunshine;
        private static readonly Color Lavender = new Color(0.78f, 0.70f, 0.95f);

        public static WorldTheme Build(WorldBuildContext ctx, WorldTheme theme)
        {
            WorldPalette palette = WorldBuildContext.Palette(Folder + "/Palette_Desert.asset", p => p.EditorSetup(
                new Color(0.42f, 0.70f, 0.95f), new Color(1.00f, 0.80f, 0.66f), new Color(1.00f, 0.88f, 0.62f),
                new Color(1.00f, 0.87f, 0.70f), 45f, 140f, 0.95f,
                new Color(1.00f, 0.93f, 0.76f), 1.15f, 60f, -25f,
                new Color(1.00f, 0.92f, 0.82f), new Color(1.00f, 0.88f, 0.62f), new Color(1.00f, 0.95f, 0.80f),
                new[] { Sunshine, new Color(0.76f, 0.56f, 0.34f), Coral, Turquoise }, 0.0016f));

            Material shimmer = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Toon_Shimmer", "EdgePals/ToonFoliage", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetFloat("_WindStrength", 0.45f);
                m.SetFloat("_WindSpeed", 3f);
                m.SetFloat("_RimStrength", 0f);
            });
            Material sandMaterial = EdgePalsWorldPrefabs.GetOrCreateMaterial("M_Particle_Sand", "EdgePals/Particle", m =>
            {
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Softness", 0.7f);
            });

            GameObject palm = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_Palm", PalmTree(), ctx.Foliage);
            GameObject pyramid = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_ToyPyramid", ToyPyramid(3f), ctx.Solid);
            GameObject pots = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_Pots", Pots(), ctx.Solid);
            GameObject canopy = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_Canopy", Canopy(), ctx.Solid);
            GameObject rocks = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_SandRocks", SandRocks(), ctx.Solid);
            GameObject grass = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_DuneGrass", DuneGrass(), ctx.Foliage);
            GameObject sphinx = EdgePalsWorldPrefabs.GeneratedProp("P_Gen_CatSphinx", CatSphinx(), ctx.Solid);

            var props = WorldBuildContext.GetOrCreate<PropSet>(Folder + "/PropSet_Desert.asset");
            props.SetEntries(new List<PropEntry>
            {
                WorldBuildContext.Baked(palm, PropSide.Both, 1.0f, 2f, 12f, 1.4f, true),
                WorldBuildContext.Baked(pyramid, PropSide.Both, 0.4f, 6f, 14f, 2.2f),
                WorldBuildContext.Baked(pots, PropSide.Both, 0.6f, 0.8f, 5f, 0.8f),
                WorldBuildContext.Baked(canopy, PropSide.Both, 0.35f, 2.5f, 7f, 1.8f, false, false),
                WorldBuildContext.Baked(rocks, PropSide.Both, 0.5f, 1f, 10f, 0.8f),
                WorldBuildContext.Baked(grass, PropSide.Both, 0.9f, 0.4f, 8f, 0.4f, true),
                WorldBuildContext.Hero(sphinx, PropSide.Both, 7f, 10f, 3.5f)
            });
            props.SetLayout(6, 1, false, GroundProfile.MeadowVerge);
            EditorUtility.SetDirty(props);

            TrackConfig config = ctx.Config;
            Mesh ground = EdgePalsWorldPrefabs.Save(EdgePalsWorldMeshes.Ground(config.LaneCount, config.LaneWidth, 0.75f,
                new Color(1.00f, 0.93f, 0.76f), new Color(0.98f, 0.90f, 0.71f), Turquoise, SandDeep, "Desert_Ground"), "Desert_Ground");
            List<SegmentEntry> segments = EdgePalsWorldPrefabs.BuildWorldSegments(ctx.MeadowLibrary, World, (root, dressing, segmentName, seed) =>
            {
                EdgePalsWorldPrefabs.SetGround(root, ground);
                var solid = new EdgePalsMeshBuilder();
                var foliage = new EdgePalsMeshBuilder();
                EdgePalsWorldMeshes.AddVerges(solid, SandLight, Sand, SandDeep);
                AddPostsAndRope(solid, -WorldGround.TrackEdge);
                AddPostsAndRope(solid, WorldGround.TrackEdge);
                EdgePalsWorldMeshes.BakeProps(props, seed, solid, foliage, null, null);
                WorldBuildContext.AddDressingPart(dressing, "Solid", solid, World, segmentName, ctx.Solid, true);
                WorldBuildContext.AddDressingPart(dressing, "Foliage", foliage, World, segmentName, ctx.Foliage, true);
            });
            TrackSegmentLibrary library = WorldBuildContext.Library(Folder + "/TrackSegmentLibrary_Desert.asset", segments);

            var skins = new List<ObstacleSkin>();
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.SmallBarrier, "SmallBarrier", SandPile(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.LowTunnel, "LowTunnel", PawArchway(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.Crate, "Crate", SandstoneBlock(), Vector3.zero, ctx.Solid, false);
            EdgePalsWorldPrefabs.AddSkin(skins, World, ObstacleKind.MovingSoftObstacle, "BouncyToy", ClayPot(), new Vector3(0f, 0.6f, 0f), ctx.Solid, true, 0.55f);

            GameObject gatewayPrefab = BuildSandGate(ctx, ground);
            var gateway = WorldBuildContext.GetOrCreate<GatewayDefinition>(Folder + "/Gateway_ToDesert.asset");
            gateway.EditorSetup("sandgate_to_desert", gatewayPrefab, null, theme);
            EditorUtility.SetDirty(gateway);

            Mesh dunes = EdgePalsWorldPrefabs.Save(Dunes(EdgePalsVisualsContent.BackdropPeriod, -40f, 320f), "Desert_Dunes");
            Mesh landmarks = EdgePalsWorldPrefabs.Save(Landmarks(EdgePalsVisualsContent.BackdropPeriod, -40f, 320f), "Desert_Landmarks");
            GameObject backdrop = EdgePalsWorldPrefabs.SavePrefab("Backdrop_Desert", root =>
            {
                EdgePalsWorldPrefabs.AddPart(root, "Dunes", dunes, shimmer, false);
                EdgePalsWorldPrefabs.AddPart(root, "Landmarks", landmarks, ctx.Hills, false);
                root.AddComponent<WorldBackdrop>().Configure(theme);
            });

            // Sand drifting sideways, low over the ground.
            GameObject weather = EdgePalsWorldPrefabs.BuildWeather("Weather_Desert", theme, sandMaterial, 40, 12f, new Vector2(0.05f, 0.12f),
                new Color(1f, 0.9f, 0.68f, 0.9f), new Color(1f, 0.82f, 0.6f, 0.8f), 0f,
                new Vector3(26f, 0.8f, 34f), new Vector3(-6f, 0.5f, 18f), new Vector3(3.5f, 0f, 0f));

            theme.EditorSetup(Id, "Golden Desert", palette, props, library, skins, backdrop, weather, null,
                new List<GatewayDefinition> { gateway }, "music_desert", "amb_desert_breeze");
            EditorUtility.SetDirty(theme);
            return theme;
        }

        // -----------------------------------------------------------------
        // Segment pieces and props
        // -----------------------------------------------------------------

        /// <summary>Striped turquoise-and-cream posts with a cream rope.</summary>
        private static void AddPostsAndRope(EdgePalsMeshBuilder b, float x)
        {
            const float length = EdgePalsWorldMeshes.SegmentLength;
            for (float z = 1.5f; z < length; z += 3f)
            {
                b.Cylinder(Matrix4x4.Translate(new Vector3(x, 0.2f, z)), 0.08f, 0.4f, 6, Turquoise);
                b.Cylinder(Matrix4x4.Translate(new Vector3(x, 0.5f, z)), 0.08f, 0.2f, 6, Cream);
                b.Sphere(Matrix4x4.Translate(new Vector3(x, 0.66f, z)), Vector3.one * 0.1f, 4, 2, Sunshine);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(x, 0.52f, length * 0.5f)), new Vector3(0.05f, 0.05f, length), 0f, 0, Cream, 2.5f);
        }

        /// <summary>A palm: a gently curved trunk, drooping fronds and coconuts. Sways (foliage).</summary>
        private static Mesh PalmTree()
        {
            var b = new EdgePalsMeshBuilder();
            Vector3 previous = Vector3.zero;
            for (int i = 1; i <= 6; i++)
            {
                float t = i / 6f;
                var p = new Vector3(Mathf.Sin(t * 1.2f) * 0.5f, t * 3.6f, 0f);
                EdgePalsWorldMeshes.Tube(b, previous, p, 0.17f - t * 0.05f, i % 2 == 0 ? Trunk : SandstoneDark, 6, t * 0.15f);
                previous = p;
            }

            for (int f = 0; f < 7; f++)
            {
                Quaternion yaw = Quaternion.Euler(0f, f * (360f / 7f), 0f);
                Vector3 dir = yaw * Vector3.forward;
                b.Sphere(Matrix4x4.TRS(previous + dir * 0.85f + Vector3.down * 0.15f, yaw * Quaternion.Euler(28f, 0f, 0f), Vector3.one),
                    new Vector3(0.3f, 0.06f, 0.95f), 6, 2, f % 2 == 0 ? Palm : PalmDark, 0.9f);
            }

            for (int c = 0; c < 3; c++)
            {
                Vector3 offset = Quaternion.Euler(0f, c * 120f, 0f) * new Vector3(0.18f, -0.22f, 0f);
                b.Sphere(Matrix4x4.Translate(previous + offset), Vector3.one * 0.12f, 4, 2, Trunk, 0.3f);
            }

            return b.ToMesh("Prop_Palm", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A rounded stepped toy pyramid with a golden cap.</summary>
        private static Mesh ToyPyramid(float height)
        {
            var b = new EdgePalsMeshBuilder();
            const int steps = 4;
            float stepHeight = height / (steps + 0.5f);
            for (int i = 0; i < steps; i++)
            {
                float size = height * 1.3f * (1f - i / (float)(steps + 1));
                b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, stepHeight * (i + 0.5f), 0f)), new Vector3(size, stepHeight, size), stepHeight * 0.3f, 1,
                    i % 2 == 0 ? Sandstone : SandstoneDark, 10f);
            }

            b.Cylinder(Matrix4x4.Translate(new Vector3(0f, stepHeight * (steps + 0.3f), 0f)), height * 0.16f, stepHeight * 0.8f, 4, Sunshine, 0f, true, 0.02f);
            return b.ToMesh("Prop_ToyPyramid", EdgePalsWorldMeshes.Pad);
        }

        private static Mesh Pots()
        {
            var b = new EdgePalsMeshBuilder();
            AddPot(b, new Vector3(0f, 0f, 0f), 1f, Terracotta, Turquoise);
            AddPot(b, new Vector3(0.6f, 0f, 0.25f), 0.75f, Sunshine, Coral);
            AddPot(b, new Vector3(-0.45f, 0f, 0.4f), 0.6f, Turquoise, Cream);
            return b.ToMesh("Prop_Pots", EdgePalsWorldMeshes.Pad);
        }

        private static void AddPot(EdgePalsMeshBuilder b, Vector3 basePoint, float s, Color body, Color band)
        {
            b.Sphere(Matrix4x4.Translate(basePoint + new Vector3(0f, 0.38f * s, 0f)), new Vector3(0.36f, 0.38f, 0.36f) * s, 8, 4, body);
            b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, 0.38f * s, 0f)), 0.37f * s, 0.09f * s, 8, band, 0f, false);
            b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, 0.8f * s, 0f)), 0.15f * s, 0.18f * s, 8, body);
            b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, 0.9f * s, 0f)), 0.2f * s, 0.05f * s, 8, band);
        }

        /// <summary>A market canopy: four poles and a coral-and-cream striped roof over a rug. Faces +Z.</summary>
        private static Mesh Canopy()
        {
            var b = new EdgePalsMeshBuilder();
            foreach (float x in new[] { -1.1f, 1.1f })
            {
                foreach (float z in new[] { -0.8f, 0.8f })
                {
                    b.Cylinder(Matrix4x4.Translate(new Vector3(x, 0.95f, z)), 0.06f, 1.9f, 6, Trunk);
                }
            }

            for (int i = 0; i < 6; i++)
            {
                float x = -1.05f + i * 0.42f;
                b.RoundedBox(Matrix4x4.TRS(new Vector3(x, 2.0f, 0f), Quaternion.Euler(12f, 0f, 0f), Vector3.one), new Vector3(0.42f, 0.06f, 2.1f), 0f, 0,
                    i % 2 == 0 ? Coral : Cream, 10f);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.02f, 0f)), new Vector3(2f, 0.03f, 1.4f), 0f, 0, Turquoise, 10f);
            AddPot(b, new Vector3(0.6f, 0.03f, 0.2f), 0.6f, Terracotta, Sunshine);
            return b.ToMesh("Prop_Canopy", EdgePalsWorldMeshes.Pad);
        }

        private static Mesh SandRocks()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.25f, 0f)), new Vector3(0.55f, 0.4f, 0.45f), 9, 5, Sandstone);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.45f, 0.15f, 0.2f)), new Vector3(0.3f, 0.22f, 0.28f), 8, 4, SandstoneDark);
            return b.ToMesh("Prop_SandRocks", EdgePalsWorldMeshes.Pad);
        }

        private static Mesh DuneGrass()
        {
            var b = new EdgePalsMeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                Quaternion tilt = Quaternion.Euler(Mathf.Sin(i * 2.1f) * 20f, i * 60f, Mathf.Cos(i * 1.3f) * 20f);
                b.RoundedBox(Matrix4x4.TRS(tilt * new Vector3(0f, 0.25f, 0f), tilt, Vector3.one), new Vector3(0.04f, 0.5f, 0.02f), 0f, 0,
                    i % 2 == 0 ? new Color(0.70f, 0.80f, 0.40f) : new Color(0.86f, 0.80f, 0.45f), 10f, 1f);
            }

            return b.ToMesh("Prop_DuneGrass", EdgePalsWorldMeshes.Pad);
        }

        /// <summary>A friendly cat sphinx lying down, facing +Z (turned to face the track): striped headdress, smile.</summary>
        private static Mesh CatSphinx()
        {
            var b = new EdgePalsMeshBuilder();
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.25f, -0.2f)), new Vector3(2.4f, 0.5f, 3.4f), 0.15f, 1, SandstoneDark, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.95f, -0.5f)), new Vector3(1.4f, 1.0f, 2.2f), 0.45f, 1, Sandstone, 10f);
            foreach (float side in new[] { -1f, 1f })
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 0.45f, 0.72f, 0.9f)), new Vector3(0.38f, 0.42f, 1.2f), 0.1f, 1, Sandstone, 10f);
                b.Sphere(Matrix4x4.Translate(new Vector3(side * 0.45f, 0.7f, 1.48f)), new Vector3(0.22f, 0.18f, 0.14f), 6, 3, Sandstone);
            }

            var head = new Vector3(0f, 2.0f, 0.55f);
            b.Sphere(Matrix4x4.Translate(head), new Vector3(0.62f, 0.56f, 0.55f), 9, 5, Sandstone);
            for (int i = 0; i < 5; i++)
            {
                float y = 1.6f + i * 0.12f;
                b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, y, 0.1f)), new Vector3(1.5f - i * 0.05f, 0.1f, 0.5f), 0f, 0, i % 2 == 0 ? Turquoise : Sunshine, 10f);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                b.Cylinder(Matrix4x4.TRS(head + new Vector3(side * 0.36f, 0.58f, 0f), Quaternion.Euler(0f, 0f, side * -18f), Vector3.one),
                    0.2f, 0.4f, 6, Sandstone, 0f, true, 0.04f);
            }

            b.Sphere(Matrix4x4.Translate(head + new Vector3(0f, -0.1f, 0.52f)), new Vector3(0.08f, 0.06f, 0.05f), 6, 3, Coral);
            EdgePalsWorldMeshes.Face(b, head + new Vector3(0f, 0.05f, 0.5f), 1.1f, new Color(1f, 0.68f, 0.6f), 1f);
            b.Sphere(Matrix4x4.Translate(head + new Vector3(0f, 0.55f, 0.35f)), new Vector3(0.12f, 0.12f, 0.06f), 6, 3, Turquoise);
            return b.ToMesh("Prop_CatSphinx", EdgePalsWorldMeshes.Pad);
        }

        // -----------------------------------------------------------------
        // Obstacle skins (each fits its validated collider)
        // -----------------------------------------------------------------

        /// <summary>Jump: a soft sand pile across the lane with a little turquoise flag. Up to 0.75m.</summary>
        private static Mesh SandPile()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.Translate(new Vector3(0f, 0.15f, 0f)), new Vector3(1.0f, 0.55f, 0.34f), 14, 7, Sand);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.5f, 0.2f, -0.06f)), new Vector3(0.4f, 0.32f, 0.28f), 10, 5, SandLight);
            b.Sphere(Matrix4x4.Translate(new Vector3(0.55f, 0.18f, 0.05f)), new Vector3(0.38f, 0.3f, 0.26f), 10, 5, SandDeep);
            b.Cylinder(Matrix4x4.Translate(new Vector3(0.2f, 0.72f, 0f)), 0.02f, 0.3f, 4, Trunk);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0.3f, 0.82f, 0f)), new Vector3(0.18f, 0.1f, 0.02f), 0f, 0, Turquoise, 10f);
            return b.ToMesh("Obstacle_SandPile", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Slide: a sandstone archway with paw-print glyphs on its lintel. Clear below 1.05m.</summary>
        private static Mesh PawArchway()
        {
            var b = new EdgePalsMeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 1.05f, 1.15f, 0f)), new Vector3(0.4f, 2.3f, 0.44f), 0.1f, 1, Sandstone, 10f);
                b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 1.05f, 0.1f, 0f)), new Vector3(0.55f, 0.2f, 0.55f), 0.05f, 1, SandstoneDark, 10f);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 2.2f, 0f)), new Vector3(2.8f, 0.6f, 0.5f), 0.12f, 1, Sandstone, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 2.55f, 0f)), new Vector3(2.9f, 0.12f, 0.56f), 0.04f, 1, Turquoise, 10f);
            for (int i = -1; i <= 1; i++)
            {
                EdgePalsWorldMeshes.PawPrint(b, new Vector3(i * 0.8f, 2.22f, -0.26f), 0.9f, i == 0 ? Coral : SandstoneDark);
            }

            return b.ToMesh("Obstacle_PawArchway", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Change lane: a rounded sandstone block with a paw emblem and a turquoise band. Fits the 1.8m cube.</summary>
        private static Mesh SandstoneBlock()
        {
            var b = new EdgePalsMeshBuilder();
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 0.8f, 0f)), Vector3.one * 1.6f, 0.2f, 2, Sandstone, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 1.25f, 0f)), new Vector3(1.64f, 0.14f, 1.64f), 0.05f, 1, Turquoise, 10f);
            EdgePalsWorldMeshes.PawPrint(b, new Vector3(0f, 0.7f, -0.81f), 1.6f, SandstoneDark);
            EdgePalsWorldMeshes.PawPrint(b, new Vector3(0f, 0.7f, 0.81f), 1.6f, SandstoneDark);
            return b.ToMesh("Obstacle_SandstoneBlock", new Vector3(0.5f, 20f, 0.5f));
        }

        /// <summary>Timing: a round clay pot lying on its side (long axis Z) so it tumbles as it drifts. Centred on its origin.</summary>
        private static Mesh ClayPot()
        {
            var b = new EdgePalsMeshBuilder();
            Quaternion along = Quaternion.Euler(90f, 0f, 0f);
            b.Sphere(Matrix4x4.identity, new Vector3(0.55f, 0.55f, 0.6f), 14, 8, Terracotta);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, 0.62f), along, Vector3.one), 0.24f, 0.25f, 10, Terracotta);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, 0.76f), along, Vector3.one), 0.3f, 0.06f, 10, Sunshine);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, 0.05f), along, Vector3.one), 0.56f, 0.12f, 14, Turquoise, 0f, false);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0f, 0f, -0.25f), along, Vector3.one), 0.51f, 0.07f, 14, Cream, 0f, false);
            return b.ToMesh("Obstacle_ClayPot", new Vector3(0.5f, 20f, 0.5f));
        }

        // -----------------------------------------------------------------
        // Gateway, backdrop
        // -----------------------------------------------------------------

        /// <summary>A big sand gate: two tapered pylons and a lintel with paw emblems, and a pyramid-and-sun sign.</summary>
        private static GameObject BuildSandGate(WorldBuildContext ctx, Mesh ground)
        {
            var b = new EdgePalsMeshBuilder();
            float z = EdgePalsWorldMeshes.SegmentLength * 0.5f;
            EdgePalsWorldMeshes.AddVerges(b, SandLight, Sand, SandDeep);
            AddPostsAndRope(b, -WorldGround.TrackEdge);
            AddPostsAndRope(b, WorldGround.TrackEdge);
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 3; i++)
                {
                    float w = 2.2f - i * 0.4f;
                    b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 6.2f, 1.1f + i * 2.1f, z)), new Vector3(w, 2.2f, w), 0.25f, 1,
                        i % 2 == 0 ? Sandstone : SandstoneDark, 10f);
                }

                b.RoundedBox(Matrix4x4.Translate(new Vector3(side * 6.2f, 3.1f, z - 0.95f)), new Vector3(1.2f, 0.18f, 0.04f), 0f, 0, Turquoise, 10f);
            }

            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 6.6f, z)), new Vector3(14.2f, 1.3f, 1.4f), 0.3f, 1, Sandstone, 10f);
            b.RoundedBox(Matrix4x4.Translate(new Vector3(0f, 7.3f, z)), new Vector3(14.6f, 0.2f, 1.5f), 0.08f, 1, Turquoise, 10f);
            for (int i = -2; i <= 2; i++)
            {
                if (i != 0)
                {
                    EdgePalsWorldMeshes.PawPrint(b, new Vector3(i * 2.6f, 6.6f, z - 0.72f), 1.6f, i % 2 == 0 ? Coral : SandstoneDark);
                }
            }

            EdgePalsWorldMeshes.Sign(b, 8.6f, z - 0.2f, Sunshine);
            var icon = new Vector3(0f, 8.5f, z - 0.55f);
            for (int i = 0; i < 3; i++)
            {
                float w = 1.2f - i * 0.36f;
                b.RoundedBox(Matrix4x4.Translate(icon + new Vector3(0.1f, -0.35f + i * 0.28f, 0f)), new Vector3(w, 0.26f, 0.08f), 0.03f, 1, SandstoneDark, 10f);
            }

            b.Sphere(Matrix4x4.Translate(icon + new Vector3(-0.45f, 0.42f, 0f)), new Vector3(0.22f, 0.22f, 0.06f), 10, 4, Sunshine);
            Mesh gate = EdgePalsWorldPrefabs.Save(b.ToMesh("Gateway_SandGate", EdgePalsWorldMeshes.Pad), "Gateway_SandGate");
            return EdgePalsWorldPrefabs.BuildGateway("Gateway_ToDesert", "Sand Gate to Golden Desert", ctx.Config, ctx.Coin, root =>
            {
                EdgePalsWorldPrefabs.AddPart(root, "Ground", ground, EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.GroundMaterial), true);
                EdgePalsWorldPrefabs.AddPart(root, "Gate", gate, ctx.Solid, true);
            });
        }

        /// <summary>
        /// Rolling dunes on both sides for the shimmer material: vertex alpha (sway) rises with
        /// distance, so only the far hills wobble in the heat.
        /// </summary>
        private static Mesh Dunes(float period, float zStart, float zEnd)
        {
            var b = new EdgePalsMeshBuilder();
            float[] xs = { 30f, 42f, 55f, 70f, 90f, 115f };
            const float rowLength = 5f;
            int rows = Mathf.CeilToInt((zEnd - zStart) / rowLength);
            foreach (float side in new[] { -1f, 1f })
            {
                int start = b.VertexCount;
                for (int row = 0; row <= rows; row++)
                {
                    float z = zStart + row * rowLength;
                    for (int c = 0; c < xs.Length; c++)
                    {
                        float phase = (z / period) * Mathf.PI * 2f;
                        float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 60f, xs[c]));
                        float y = 1f + rise * (5f + (Mathf.Sin(phase * 2f + xs[c] * 0.09f + side) * 0.5f + 0.5f) * 9f);
                        Color color = Color.Lerp(SandLight, SandDeep, c / (float)(xs.Length - 1));
                        b.AddVertex(new Vector3(xs[c] * side, y, z), Vector3.up, EdgePalsMeshBuilder.Paint(color, c >= 3 ? 1f : 0f), new Vector2(xs[c], z));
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

            return b.ToMesh("Desert_Dunes", new Vector3(5f, 60f, 5f));
        }

        /// <summary>Big rounded toy pyramids on the dunes and striped hot-air balloons, repeating every period.</summary>
        private static Mesh Landmarks(float period, float zStart, float zEnd)
        {
            var b = new EdgePalsMeshBuilder();
            int copies = Mathf.CeilToInt((zEnd - zStart) / period);
            Color[][] stripes =
            {
                new[] { Coral, Cream, Sunshine, Cream }, new[] { Turquoise, Cream, Lavender, Cream }, new[] { Sunshine, Coral, Turquoise, Coral }
            };

            for (int copy = 0; copy < copies; copy++)
            {
                float zBase = zStart + copy * period;
                for (int i = 0; i < 3; i++)
                {
                    float side = i % 2 == 0 ? 1f : -1f;
                    float height = 16f + i * 5f;
                    var basePoint = new Vector3(side * (62f + i * 10f), 4f, zBase + 15f + i * 38f);
                    const int steps = 4;
                    float stepHeight = height / steps;
                    for (int s = 0; s < steps; s++)
                    {
                        float size = height * 1.5f * (1f - s / (float)(steps + 0.6f));
                        b.RoundedBox(Matrix4x4.Translate(basePoint + new Vector3(0f, stepHeight * (s + 0.5f), 0f)), new Vector3(size, stepHeight, size),
                            0f, 0, s % 2 == 0 ? Sandstone : SandstoneDark, 60f);
                    }

                    b.Cylinder(Matrix4x4.Translate(basePoint + new Vector3(0f, height + 0.8f, 0f)), height * 0.12f, 2.4f, 4, Sunshine, 0f, true, 0.1f);
                }

                for (int i = 0; i < 4; i++)
                {
                    float side = i % 2 == 0 ? -1f : 1f;
                    var centre = new Vector3(side * (24f + i * 9f), 24f + (i % 3) * 5f, zBase + 8f + i * 29f);
                    b.Sphere(Matrix4x4.Translate(centre), new Vector3(3f, 3.6f, 3f), 8, 4, Color.white, 0f, stripes[i % stripes.Length]);
                    b.RoundedBox(Matrix4x4.Translate(centre + new Vector3(0f, -4.6f, 0f)), new Vector3(1.2f, 0.9f, 1.2f), 0.1f, 1, Trunk, 10f);
                    EdgePalsWorldMeshes.Tube(b, centre + new Vector3(-0.6f, -4.1f, 0f), centre + new Vector3(-1.6f, -2.6f, 0f), 0.04f, Cream, 4);
                    EdgePalsWorldMeshes.Tube(b, centre + new Vector3(0.6f, -4.1f, 0f), centre + new Vector3(1.6f, -2.6f, 0f), 0.04f, Cream, 4);
                }
            }

            return b.ToMesh("Desert_Landmarks", new Vector3(5f, 60f, 5f));
        }
    }
}
