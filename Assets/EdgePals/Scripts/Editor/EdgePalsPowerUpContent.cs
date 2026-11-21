using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.EditorTools.Visuals;
using EdgePals.PowerUps;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Tools > EdgePals > Power-Ups > Build Power-Up Content (P05).
    ///
    /// Generates the five power-ups, the four signature moves, the PowerUpCatalog with its
    /// placement densities, the icon and effect meshes, the bubble/ribbon materials and the
    /// pooled bubble prefab. Definitions, the catalog and materials are created only when
    /// missing, so tuned values survive a rebuild; meshes and the prefab are regenerated.
    ///
    /// Runs before the pet builder, which adds a PowerUpController and PowerUpVisuals to every
    /// pet through <see cref="AddToPet"/>.
    /// </summary>
    public static class EdgePalsPowerUpContent
    {
        private const string Root = "Assets/EdgePals";
        private const string DataFolder = Root + "/Data/PowerUps";
        private const string MeshFolder = Root + "/Art/Models/Generated/PowerUps";
        private const string MaterialFolder = Root + "/Art/Materials/PowerUps";
        private const string PrefabFolder = Root + "/Prefabs/Gameplay";
        public const string CatalogPath = DataFolder + "/PowerUpCatalog.asset";
        public const string BubblePrefabPath = PrefabFolder + "/PowerUpBubble.prefab";

        // Sunny Toybox palette (sRGB).
        private static readonly Color Sunshine = new Color(1.00f, 0.84f, 0.25f);
        private static readonly Color SkyBlue = new Color(0.53f, 0.81f, 0.92f);
        private static readonly Color Coral = new Color(1.00f, 0.52f, 0.45f);
        private static readonly Color Mint = new Color(0.60f, 0.93f, 0.78f);
        private static readonly Color Lavender = new Color(0.78f, 0.70f, 0.95f);
        private static readonly Color Caramel = new Color(0.76f, 0.56f, 0.34f);
        private static readonly Color Gold = new Color(1.00f, 0.80f, 0.22f);
        private static readonly Color White = Color.white;

        [MenuItem("Tools/EdgePals/Power-Ups/Build Power-Up Content", priority = 44)]
        public static void BuildMenu()
        {
            if (BuildAll())
            {
                Debug.Log("[EdgePals] Power-up content built. Rebuild pets (Build Pet Prefabs) to wire it into the pets.");
            }
        }

        public static bool BuildAll()
        {
            if (Shader.Find("EdgePals/Bubble") == null || Shader.Find("EdgePals/Ribbon") == null || Shader.Find("EdgePals/Toon") == null)
            {
                Debug.LogError("[EdgePals] The Bubble, Ribbon and Toon shaders must compile before building power-up content.");
                return false;
            }

            foreach (string folder in new[] { DataFolder, MeshFolder, MaterialFolder, PrefabFolder })
            {
                EdgePalsVisualsContent.EnsureFolder(folder);
            }

            Material icon = GetOrCreateMaterial("M_PowerUp_Icon", "EdgePals/Toon", m =>
            {
                m.SetFloat("_UseVertexColor", 1f);
                m.SetFloat("_RimStrength", 0.45f);
                m.SetFloat("_RimPower", 2.5f);
            });
            Material bubble = GetOrCreateMaterial("M_Bubble_PowerUp", "EdgePals/Bubble", m =>
            {
                m.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 0.10f));
                m.SetColor("_RimColor", new Color(0.70f, 0.88f, 1f, 0.85f));
                m.SetFloat("_RimPower", 2.4f);
            });
            Material shield = GetOrCreateMaterial("M_Bubble_Shield", "EdgePals/Bubble", m =>
            {
                m.SetColor("_BaseColor", new Color(0.70f, 0.90f, 1f, 0.14f));
                m.SetColor("_RimColor", new Color(0.50f, 0.80f, 1f, 0.95f));
                m.SetFloat("_RimPower", 1.8f);
            });
            Material trail = GetOrCreateMaterial("M_Ribbon_Trail", "EdgePals/Ribbon", m => m.SetFloat("_TailFade", 1f));
            Material lines = GetOrCreateMaterial("M_Ribbon_SpeedLines", "EdgePals/Ribbon", m =>
            {
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.55f));
                m.SetFloat("_TailFade", 0f);
                m.SetFloat("_DashCount", 3f);
                m.SetFloat("_ScrollSpeed", -2.5f);
            });

            Mesh zoomiesIcon = Save(ZoomiesIcon(), "PU_Icon_Zoomies");
            Mesh shieldIcon = Save(ShieldIcon(), "PU_Icon_Shield");
            Mesh magnetIcon = Save(MagnetIcon(), "PU_Icon_Magnet");
            Mesh springIcon = Save(SpringIcon(), "PU_Icon_Spring");
            Mesh coinsIcon = Save(DoubleCoinsIcon(), "PU_Icon_DoubleCoins");
            Save(BubbleShell(0.6f, 20, 12), "PU_BubbleShell");
            Save(BubbleShell(0.5f, 24, 14), "PU_ShieldSphere");
            Save(MagnetArc(), "PU_MagnetArc");
            Save(Coil(0.075f, 0.16f, 3f, 0.018f, Mint), "PU_PawCoil");
            Save(SpeedLines(), "PU_SpeedLines");

            var powerUps = new List<PowerUpDefinition>
            {
                GetOrCreatePowerUp("zoomies", "Zoomies", PowerUpEffect.Zoomies, 3f, 1.18f, 1f, Sunshine, zoomiesIcon, icon),
                GetOrCreatePowerUp("bubble_shield", "Bubble Shield", PowerUpEffect.BubbleShield, 15f, 0f, 0f, SkyBlue, shieldIcon, icon),
                GetOrCreatePowerUp("paw_magnet", "Paw Magnet", PowerUpEffect.PawMagnet, 6f, 12f, 0f, Coral, magnetIcon, icon),
                GetOrCreatePowerUp("spring_paws", "Spring Paws", PowerUpEffect.SpringPaws, 10f, 3f, 0f, Mint, springIcon, icon),
                GetOrCreatePowerUp("double_coins", "Double Coins", PowerUpEffect.DoubleCoins, 8f, 2f, 0f, Lavender, coinsIcon, icon),
            };

            // Charge costs are the balance knob between pets (see PetBalanceSimulationTests): the
            // three rescue moves cost 20 coins; Mini Zoomies is a guaranteed speed gain, so it
            // costs 40 and lasts 1 s (the P05 brief's 1.5 s won Pepper 33-39% of races).
            var signatures = new List<SignatureMoveDefinition>
            {
                GetOrCreateSignature("happy_bark", "Happy Bark", SignatureEffect.HappyBark, 20, 5f, 0f),
                GetOrCreateSignature("cat_dash", "Cat Dash", SignatureEffect.CatDash, 20, 0.08f, 0.4f),
                GetOrCreateSignature("super_hop", "Super Hop", SignatureEffect.SuperHop, 20, 1f, 0f),
                GetOrCreateSignature("mini_zoomies", "Mini Zoomies", SignatureEffect.MiniZoomies, 40, 1f, 0f),
            };

            var catalog = AssetDatabase.LoadAssetAtPath<PowerUpCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PowerUpCatalog>();
                catalog.EditorSet(powerUps, signatures, DefaultDensities());
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            else
            {
                // Keep tuned densities; refresh the definition lists.
                bool noDensities = new SerializedObject(catalog).FindProperty("densities").arraySize == 0;
                catalog.EditorSet(powerUps, signatures, noDensities ? DefaultDensities() : CurrentDensities(catalog));
                EditorUtility.SetDirty(catalog);
            }

            BuildBubblePrefab(bubble, icon, zoomiesIcon);
            SetAiSignatureSkills();

            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] P05 power-up content: 5 power-ups, 4 signature moves, catalog and bubble prefab.");
            return true;
        }

        /// <summary>Adds the power-up components to a pet prefab root being built by the pet builder.</summary>
        public static void AddToPet(GameObject root)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PowerUpCatalog>(CatalogPath);
            var controller = root.AddComponent<PowerUpController>();
            controller.SetCatalog(catalog);

            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Coral, 0f), new GradientColorKey(Sunshine, 0.25f), new GradientColorKey(Mint, 0.5f),
                    new GradientColorKey(SkyBlue, 0.75f), new GradientColorKey(Lavender, 1f)
                },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });

            Material icon = LoadMaterial("M_PowerUp_Icon");
            root.AddComponent<PowerUpVisuals>().EditorSetup(
                LoadMesh("PU_ShieldSphere"), LoadMaterial("M_Bubble_Shield"),
                LoadMesh("PU_MagnetArc"), icon,
                LoadMesh("PU_PawCoil"), icon,
                LoadMaterial("M_Ribbon_Trail"), gradient,
                LoadMesh("PU_SpeedLines"), LoadMaterial("M_Ribbon_SpeedLines"),
                EdgePalsVisualsContent.GetMaterial(EdgePalsVisualsContent.CoinMaterial));
        }

        public static PowerUpCatalog LoadCatalog()
        {
            return AssetDatabase.LoadAssetAtPath<PowerUpCatalog>(CatalogPath);
        }

        public static GameObject LoadBubblePrefab()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(BubblePrefabPath);
        }

        // -----------------------------------------------------------------
        // Data
        // -----------------------------------------------------------------

        private static List<PowerUpDensity> DefaultDensities()
        {
            // Weights in catalog order: Zoomies, Shield, Magnet, Spring, Double Coins.
            return new List<PowerUpDensity>
            {
                new PowerUpDensity { difficulty = SegmentDifficulty.VeryEasy, chancePerSegment = 0.35f, weights = new float[0] },
                new PowerUpDensity { difficulty = SegmentDifficulty.Easy, chancePerSegment = 0.5f, weights = new[] { 1.4f, 1.5f, 1.5f, 1f, 1.2f } },
                new PowerUpDensity { difficulty = SegmentDifficulty.Moderate, chancePerSegment = 0.55f, weights = new[] { 1.4f, 1.3f, 1f, 1.2f, 1f } },
                new PowerUpDensity { difficulty = SegmentDifficulty.Exciting, chancePerSegment = 0.6f, weights = new[] { 1.6f, 1.3f, 0.8f, 1.2f, 0.8f } },
            };
        }

        private static List<PowerUpDensity> CurrentDensities(PowerUpCatalog catalog)
        {
            var result = new List<PowerUpDensity>();
            foreach (SegmentDifficulty difficulty in System.Enum.GetValues(typeof(SegmentDifficulty)))
            {
                PowerUpDensity density = catalog.GetDensity(difficulty);
                if (density != null)
                {
                    result.Add(density);
                }
            }

            return result;
        }

        private static PowerUpDefinition GetOrCreatePowerUp(string id, string displayName, PowerUpEffect effect, float duration,
            float magnitude, float settle, Color tint, Mesh iconMesh, Material iconMaterial)
        {
            string path = DataFolder + "/PowerUp_" + id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<PowerUpDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<PowerUpDefinition>();
                definition.EditorSetup(id, displayName, effect, duration, magnitude, settle, tint, iconMesh, iconMaterial);
                AssetDatabase.CreateAsset(definition, path);
                return definition;
            }

            // Tuned numbers are kept; only the generated art references are refreshed.
            definition.EditorSetup(definition.PowerUpId, definition.DisplayName, definition.Effect, definition.Duration,
                definition.Magnitude, definition.SettleSeconds, definition.Color, iconMesh, iconMaterial);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static SignatureMoveDefinition GetOrCreateSignature(string id, string displayName, SignatureEffect effect, int charge,
            float magnitude, float immunity)
        {
            string path = DataFolder + "/Signature_" + id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<SignatureMoveDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<SignatureMoveDefinition>();
                definition.EditorSetup(id, displayName, effect, charge, magnitude, immunity);
                AssetDatabase.CreateAsset(definition, path);
            }

            return definition;
        }

        /// <summary>Easy rivals often sit on a charged move; skilled ones use it when it matters.</summary>
        private static void SetAiSignatureSkills()
        {
            string[] guids = AssetDatabase.FindAssets("t:AiProfile");
            foreach (string guid in guids)
            {
                var profile = AssetDatabase.LoadAssetAtPath<AiProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile == null)
                {
                    continue;
                }

                float skill = profile.Tier == AiSkillTier.Easy ? 0.45f : profile.Tier == AiSkillTier.Skilled ? 0.95f : 0.7f;
                profile.SetSignatureSkill(skill);
                EditorUtility.SetDirty(profile);
            }
        }

        // -----------------------------------------------------------------
        // Prefab
        // -----------------------------------------------------------------

        private static void BuildBubblePrefab(Material bubble, Material icon, Mesh defaultIcon)
        {
            var root = new GameObject("PowerUpBubble");
            try
            {
                var sphere = root.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.radius = 0.8f;

                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);

                var shell = new GameObject("Shell");
                shell.transform.SetParent(visual.transform, false);
                shell.AddComponent<MeshFilter>().sharedMesh = LoadMesh("PU_BubbleShell");
                var shellRenderer = shell.AddComponent<MeshRenderer>();
                shellRenderer.sharedMaterial = bubble;
                shellRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shellRenderer.receiveShadows = false;

                var iconObject = new GameObject("Icon");
                iconObject.transform.SetParent(visual.transform, false);
                MeshFilter iconFilter = iconObject.AddComponent<MeshFilter>();
                iconFilter.sharedMesh = defaultIcon;
                var iconRenderer = iconObject.AddComponent<MeshRenderer>();
                iconRenderer.sharedMaterial = icon;
                iconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                iconRenderer.receiveShadows = false;

                var pickup = root.AddComponent<PowerUpBubble>();
                EdgePalsRaceField.ApplyProperties(pickup,
                    ("visualRoot", (object)visual),
                    ("iconFilter", iconFilter),
                    ("iconRenderer", iconRenderer));

                PrefabUtility.SaveAsPrefabAsset(root, BubblePrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // -----------------------------------------------------------------
        // Meshes. Icons are about 0.7 m across, facing -Z (towards the chasing camera).
        // -----------------------------------------------------------------

        private static EdgePalsMeshBuilder ZoomiesIcon()
        {
            // A chunky lightning bolt - speed, not danger: sunshine yellow, two overlapping
            // convex slabs (upper parallelogram, lower spike) extruded 0.1 m.
            var b = new EdgePalsMeshBuilder();
            AddPrism(b, new[] { new Vector2(-0.02f, 0.36f), new Vector2(0.17f, 0.36f), new Vector2(0.06f, 0.06f), new Vector2(-0.16f, 0.02f) }, 0.1f, Sunshine);
            AddPrism(b, new[] { new Vector2(-0.16f, 0.06f), new Vector2(0.15f, 0.06f), new Vector2(-0.07f, -0.36f) }, 0.1f, Sunshine);
            return b;
        }

        /// <summary>A convex polygon in the XY plane (either winding), extruded along Z and centred on it.</summary>
        private static void AddPrism(EdgePalsMeshBuilder b, Vector2[] outline, float depth, Color color)
        {
            float area = 0f;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 p0 = outline[i];
                Vector2 p1 = outline[(i + 1) % outline.Length];
                area += p0.x * p1.y - p1.x * p0.y;
            }

            if (area < 0f)
            {
                // Clockwise: reverse, so the side normals below point outwards.
                outline = (Vector2[])outline.Clone();
                System.Array.Reverse(outline);
            }

            Color paint = EdgePalsMeshBuilder.Paint(color);
            float half = depth * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                var normal = new Vector3(0f, 0f, side);
                int first = b.VertexCount;
                foreach (Vector2 p in outline)
                {
                    b.AddVertex(new Vector3(p.x, p.y, side * half), normal, paint, p);
                }

                for (int i = 1; i < outline.Length - 1; i++)
                {
                    b.AddTriangle(first, first + i, first + i + 1);
                }
            }

            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i];
                Vector2 c = outline[(i + 1) % outline.Length];
                Vector2 edge = (c - a).normalized;
                var normal = new Vector3(edge.y, -edge.x, 0f);
                int v0 = b.AddVertex(new Vector3(a.x, a.y, -half), normal, paint, a);
                int v1 = b.AddVertex(new Vector3(c.x, c.y, -half), normal, paint, c);
                int v2 = b.AddVertex(new Vector3(c.x, c.y, half), normal, paint, c);
                int v3 = b.AddVertex(new Vector3(a.x, a.y, half), normal, paint, a);
                b.AddQuad(v0, v1, v2, v3);
            }
        }

        private static EdgePalsMeshBuilder ShieldIcon()
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.identity, Vector3.one * 0.26f, 16, 10, SkyBlue);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.09f, 0.1f, -0.2f)), Vector3.one * 0.06f, 8, 6, White);
            return b;
        }

        private static EdgePalsMeshBuilder MagnetIcon()
        {
            // A horseshoe magnet: coral U with white tips.
            var b = new EdgePalsMeshBuilder();
            const float radius = 0.17f;
            const float tube = 0.07f;
            AddArc(b, Vector3.zero, radius, 180f, 360f, tube, Coral, Vector3.forward, 8);
            b.Cylinder(Matrix4x4.Translate(new Vector3(-radius, 0.12f, 0f)), tube, 0.24f, 10, Coral);
            b.Cylinder(Matrix4x4.Translate(new Vector3(radius, 0.12f, 0f)), tube, 0.24f, 10, Coral);
            b.Cylinder(Matrix4x4.Translate(new Vector3(-radius, 0.28f, 0f)), tube * 1.02f, 0.09f, 10, White);
            b.Cylinder(Matrix4x4.Translate(new Vector3(radius, 0.28f, 0f)), tube * 1.02f, 0.09f, 10, White);
            return b;
        }

        private static EdgePalsMeshBuilder SpringIcon()
        {
            EdgePalsMeshBuilder b = Coil(0.17f, 0.36f, 3.5f, 0.035f, Mint, -0.24f);
            b.Sphere(Matrix4x4.TRS(new Vector3(0f, 0.17f, 0f), Quaternion.identity, Vector3.one), new Vector3(0.2f, 0.09f, 0.2f), 14, 8, Caramel);
            return b;
        }

        private static EdgePalsMeshBuilder DoubleCoinsIcon()
        {
            // Two coins, one in front of the other.
            var b = new EdgePalsMeshBuilder();
            Quaternion face = Quaternion.Euler(90f, 0f, 0f);
            b.Cylinder(Matrix4x4.TRS(new Vector3(0.09f, 0.08f, 0.05f), face, Vector3.one), 0.2f, 0.06f, 20, Gold);
            b.Cylinder(Matrix4x4.TRS(new Vector3(-0.09f, -0.08f, -0.05f), face, Vector3.one), 0.2f, 0.06f, 20, Gold);
            b.Sphere(Matrix4x4.Translate(new Vector3(-0.09f, -0.08f, -0.09f)), new Vector3(0.07f, 0.07f, 0.02f), 10, 6, White);
            return b;
        }

        private static EdgePalsMeshBuilder BubbleShell(float radius, int longitude, int latitude)
        {
            var b = new EdgePalsMeshBuilder();
            b.Sphere(Matrix4x4.identity, Vector3.one * radius, longitude, latitude, White);
            return b;
        }

        /// <summary>A gold three-quarter ring around the pet: the magnet's pull, circling.</summary>
        private static EdgePalsMeshBuilder MagnetArc()
        {
            var b = new EdgePalsMeshBuilder();
            AddArc(b, Vector3.zero, 0.8f, 0f, 250f, 0.045f, Gold, Vector3.up, 24);
            b.Sphere(Matrix4x4.Translate(ArcPoint(Vector3.zero, 0.8f, 250f, Vector3.up)), Vector3.one * 0.09f, 10, 6, Coral);
            return b;
        }

        private static EdgePalsMeshBuilder Coil(float radius, float height, float turns, float wire, Color color, float baseY = 0f)
        {
            var b = new EdgePalsMeshBuilder();
            int steps = Mathf.CeilToInt(turns * 10f);
            Vector3 previous = Vector3.zero;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float angle = t * turns * Mathf.PI * 2f;
                var point = new Vector3(Mathf.Cos(angle) * radius, baseY + t * height, Mathf.Sin(angle) * radius);
                if (i > 0)
                {
                    AddTube(b, previous, point, wire, color);
                }

                previous = point;
            }

            return b;
        }

        private static void AddArc(EdgePalsMeshBuilder b, Vector3 centre, float radius, float fromDegrees, float toDegrees, float tube,
            Color color, Vector3 axis, int steps)
        {
            Vector3 previous = ArcPoint(centre, radius, fromDegrees, axis);
            for (int i = 1; i <= steps; i++)
            {
                float degrees = Mathf.Lerp(fromDegrees, toDegrees, i / (float)steps);
                Vector3 point = ArcPoint(centre, radius, degrees, axis);
                AddTube(b, previous, point, tube, color);
                previous = point;
            }
        }

        private static Vector3 ArcPoint(Vector3 centre, float radius, float degrees, Vector3 axis)
        {
            float a = degrees * Mathf.Deg2Rad;
            return axis == Vector3.up
                ? centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius
                : centre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
        }

        /// <summary>
        /// A short open cylinder from a to b. No ball joints: at these sizes the seams between
        /// chained tubes are invisible, and joints cost ~4x the triangles (budget, P05).
        /// </summary>
        private static void AddTube(EdgePalsMeshBuilder b, Vector3 from, Vector3 to, float radius, Color color)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 0.0001f)
            {
                return;
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction / length);
            // Slightly overlong so neighbouring tubes overlap at the bends.
            b.Cylinder(Matrix4x4.TRS((from + to) * 0.5f, rotation, Vector3.one), radius, length + radius * 0.6f, 6, color, 0f, false);
        }

        /// <summary>
        /// Streaks around the edge of the view, in camera space (the object sits 1.5 m in front
        /// of the camera). Each is a thin quad running away from the camera; the Ribbon shader's
        /// dashes make them rush past. No particles.
        /// </summary>
        private static EdgePalsMeshBuilder SpeedLines()
        {
            var b = new EdgePalsMeshBuilder();
            var random = new EdgePals.Utilities.SeededRandom(551);
            Color color = new Color(1f, 1f, 1f, 1f);
            const int count = 18;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + random.Range(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
                var radial = new Vector3(Mathf.Cos(angle) * 2.0f, Mathf.Sin(angle) * 1.05f, 0f);
                radial *= random.Range(0.95f, 1.25f);
                Vector3 tangent = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f) * random.Range(0.012f, 0.025f);
                float near = random.Range(-0.5f, 0.5f);
                float far = near + random.Range(3f, 6f);

                Vector3 normal = -radial.normalized;
                int v0 = b.AddVertex(radial - tangent + Vector3.forward * near, normal, color, new Vector2(0f, 0f));
                int v1 = b.AddVertex(radial + tangent + Vector3.forward * near, normal, color, new Vector2(0f, 1f));
                int v2 = b.AddVertex(radial + tangent + Vector3.forward * far, normal, color, new Vector2(1f, 1f));
                int v3 = b.AddVertex(radial - tangent + Vector3.forward * far, normal, color, new Vector2(1f, 0f));
                b.AddTriangleRaw(v0, v1, v2);
                b.AddTriangleRaw(v0, v2, v3);
            }

            return b;
        }

        // -----------------------------------------------------------------
        // Assets
        // -----------------------------------------------------------------

        private static Mesh Save(EdgePalsMeshBuilder builder, string meshName)
        {
            Mesh mesh = builder.ToMesh(meshName, EdgePalsMeadowMeshes.CurvePadding);
            return EdgePalsVisualsContent.SaveMesh(mesh, MeshFolder + "/" + meshName + ".asset");
        }

        private static Mesh LoadMesh(string meshName)
        {
            return AssetDatabase.LoadAssetAtPath<Mesh>(MeshFolder + "/" + meshName + ".asset");
        }

        private static Material LoadMaterial(string materialName)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + materialName + ".mat");
        }

        private static Material GetOrCreateMaterial(string materialName, string shaderName, System.Action<Material> initialise)
        {
            string path = MaterialFolder + "/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }

            material = new Material(Shader.Find(shaderName));
            initialise?.Invoke(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
