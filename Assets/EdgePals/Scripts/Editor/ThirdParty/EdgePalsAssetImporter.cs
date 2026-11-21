using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using EdgePals.EditorTools.Visuals;
using EdgePals.Visuals;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.ThirdParty
{
    /// <summary>
    /// Tools > EdgePals > Assets > Import Third-Party Pack...
    ///
    /// Takes an approved pack's zip from _TempPlanning/Downloads and turns the models listed in
    /// <see cref="EdgePalsPackCatalog"/> into EdgePals props:
    ///
    ///   1. copies only those models (and their colour texture) into Assets/ThirdParty/&lt;Pack&gt;/,
    ///      where <see cref="EdgePalsThirdPartyPostprocessor"/> applies the import rules;
    ///   2. bakes each one into a single mesh with vertex colours - the pack's colours (and
    ///      colour-map texture) recoloured onto the Sunny Toybox palette, wind-sway weights in
    ///      alpha, scaled to its real height in metres, pivot at the bottom centre;
    ///   3. wraps it in a prefab (Prefabs/Environment/Props/P_&lt;Pack&gt;_&lt;model&gt;) using the shared
    ///      EdgePals toon materials, so every pack looks like one game and batches together;
    ///   4. adds it to the meadow PropSet and records the pack in Assets/ThirdParty/LICENSES.md.
    ///
    /// Baking to vertex colours instead of keeping one material per pack atlas means every
    /// prop, from every pack, shares one material: no texture memory and the fewest draw calls.
    /// Nothing here touches gameplay.
    /// </summary>
    public static class EdgePalsAssetImporter
    {
        public const string ThirdPartyRoot = "Assets/ThirdParty";
        public const string PropPrefabFolder = "Assets/EdgePals/Prefabs/Environment/Props";
        public const string PropMeshFolder = "Assets/EdgePals/Art/Models/Props";
        public const string MeadowPropSetPath = EdgePalsVisualsContent.MeadowPropSetPath;
        private const string LicensesPath = ThirdPartyRoot + "/LICENSES.md";

        public static string DownloadsFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Downloads"));

        [MenuItem("Tools/EdgePals/Assets/Import Third-Party Pack...", priority = 70)]
        public static void ImportPackMenu()
        {
            string zip = EditorUtility.OpenFilePanel("EdgePals - Import approved pack", DownloadsFolder, "zip");
            if (string.IsNullOrEmpty(zip))
            {
                return;
            }

            if (ImportPack(zip) &&
                EditorUtility.DisplayDialog("EdgePals - Pack imported",
                    "Rebuild the meadow dressing and Race01 so the new props appear?", "Rebuild", "Later"))
            {
                EdgePalsVisualsContent.BuildMeadowDressingMenu();
            }
        }

        [MenuItem("Tools/EdgePals/Assets/Import All Known Packs From Downloads", priority = 71)]
        public static void ImportAllKnownPacksMenu()
        {
            ImportAllKnownPacks();
        }

        /// <summary>Folders imported only to evaluate a pack that was then not chosen (P04: Kenney Cube Pets).</summary>
        private static readonly string[] EvaluationImports = { ThirdPartyRoot + "/KenneyCubePets" };

        /// <summary>Removes evaluation-only imports through the AssetDatabase, so .meta files are handled correctly.</summary>
        [MenuItem("Tools/EdgePals/Assets/Remove Evaluation Imports", priority = 72)]
        public static void RemoveEvaluationImports()
        {
            foreach (string folder in EvaluationImports)
            {
                if (AssetDatabase.IsValidFolder(folder))
                {
                    AssetDatabase.DeleteAsset(folder);
                    Debug.Log("[EdgePals] Removed evaluation import " + folder + ". Its zip stays in _TempPlanning/Downloads.");
                }
            }
        }

        /// <summary>Imports every zip in the downloads folder that the catalog knows. Returns how many.</summary>
        public static int ImportAllKnownPacks()
        {
            if (!Directory.Exists(DownloadsFolder))
            {
                return 0;
            }

            int imported = 0;
            foreach (string zip in Directory.GetFiles(DownloadsFolder, "*.zip"))
            {
                if (EdgePalsPackCatalog.FindForZip(Path.GetFileName(zip)) != null && ImportPack(zip))
                {
                    imported++;
                }
            }

            return imported;
        }

        public static bool ImportPack(string zipPath)
        {
            PackSpec pack = EdgePalsPackCatalog.FindForZip(Path.GetFileName(zipPath));
            if (pack == null)
            {
                Debug.LogError("[EdgePals] '" + Path.GetFileName(zipPath) + "' is not in EdgePalsPackCatalog. " +
                               "Only approved packs listed there can be imported.");
                return false;
            }

            string packFolder = ThirdPartyRoot + "/" + pack.Id;
            EdgePalsVisualsContent.EnsureFolder(packFolder + "/Models/Textures");
            EdgePalsVisualsContent.EnsureFolder(PropPrefabFolder);
            EdgePalsVisualsContent.EnsureFolder(PropMeshFolder + "/" + pack.Id);

            int extracted = Extract(zipPath, pack, packFolder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var entries = new List<PropEntry>();
            int baked = 0;
            int triangles = 0;
            foreach (PropSpec spec in pack.Props)
            {
                string modelPath = packFolder + "/Models/" + spec.File + ".fbx";
                GameObject prefab = BakeProp(pack, spec, modelPath, out int propTriangles);
                if (prefab == null)
                {
                    continue;
                }

                baked++;
                triangles += propTriangles;
                if (!spec.InMeadowSet)
                {
                    continue;
                }

                entries.Add(new PropEntry
                {
                    prefab = prefab,
                    weight = spec.Weight,
                    placement = spec.Placement,
                    side = PropSide.Both,
                    minDistance = spec.MinDistance,
                    maxDistance = spec.MaxDistance,
                    clearance = spec.Clearance,
                    scaleRange = spec.Kind == PropKind.Hero ? Vector2.one : new Vector2(0.85f, 1.2f),
                    randomYaw = spec.Kind != PropKind.Hero,
                    isFoliage = spec.IsFoliage
                });
            }

            UpdatePropSet(pack, entries);
            RecordLicense(pack, baked);
            AssetDatabase.SaveAssets();

            Debug.Log("[EdgePals] Imported " + pack.DisplayName + ": " + extracted + " files extracted, " + baked + "/" +
                      pack.Props.Length + " props baked (" + triangles + " triangles in total, average " +
                      (baked > 0 ? triangles / baked : 0) + " per prop).");
            return baked > 0;
        }

        // -----------------------------------------------------------------
        // Extraction
        // -----------------------------------------------------------------

        /// <summary>Copies only the catalogued models, their colour textures and the licence file.</summary>
        private static int Extract(string zipPath, PackSpec pack, string packFolder)
        {
            var wanted = new Dictionary<string, string>();
            foreach (PropSpec spec in pack.Props)
            {
                wanted[pack.ModelFolderInZip + spec.File + ".fbx"] = packFolder + "/Models/" + spec.File + ".fbx";
            }

            foreach (string texture in pack.TextureFilesInZip)
            {
                wanted[texture] = packFolder + "/Models/Textures/" + Path.GetFileName(texture);
            }

            wanted[pack.LicenseFileInZip] = packFolder + "/License.txt";

            int count = 0;
            using (FileStream stream = File.OpenRead(zipPath))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (!wanted.TryGetValue(entry.FullName, out string destination))
                    {
                        continue;
                    }

                    string fullDestination = Path.GetFullPath(Path.Combine(Application.dataPath, "..", destination));
                    using (Stream input = entry.Open())
                    using (FileStream output = File.Create(fullDestination))
                    {
                        input.CopyTo(output);
                    }

                    count++;
                }
            }

            return count;
        }

        // -----------------------------------------------------------------
        // Baking
        // -----------------------------------------------------------------

        private static GameObject BakeProp(PackSpec pack, PropSpec spec, string modelPath, out int triangleCount)
        {
            triangleCount = 0;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogWarning("[EdgePals] " + pack.Id + ": model not found after extraction: " + modelPath);
                return null;
            }

            // Instantiated so world matrices include the importer's axis conversion.
            GameObject instance = Object.Instantiate(model);
            instance.transform.position = Vector3.zero;
            var textureCache = new Dictionary<Texture, Texture2D>();

            try
            {
                var builder = new EdgePalsMeshBuilder();
                var bounds = new Bounds();
                bool hasBounds = false;

                // First pass: bounds in the model's own space, to normalise height and pivot.
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.sharedMesh == null)
                    {
                        continue;
                    }

                    Matrix4x4 m = filter.transform.localToWorldMatrix;
                    foreach (Vector3 v in filter.sharedMesh.vertices)
                    {
                        Vector3 p = m.MultiplyPoint3x4(v);
                        if (!hasBounds)
                        {
                            bounds = new Bounds(p, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            bounds.Encapsulate(p);
                        }
                    }
                }

                if (!hasBounds || bounds.size.y < 1e-4f)
                {
                    Debug.LogWarning("[EdgePals] " + pack.Id + "/" + spec.File + " has no usable geometry. Skipped.");
                    return null;
                }

                float scale = spec.Width > 0f
                    ? spec.Width / Mathf.Max(bounds.size.x, bounds.size.z)
                    : spec.Height / bounds.size.y;
                Matrix4x4 normalise = Matrix4x4.Scale(Vector3.one * scale) *
                                      Matrix4x4.Translate(new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z));

                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.sharedMesh == null)
                    {
                        continue;
                    }

                    var renderer = filter.GetComponent<MeshRenderer>();
                    Material[] materials = renderer != null ? renderer.sharedMaterials : new Material[0];
                    AppendSource(builder, filter.sharedMesh, normalise * filter.transform.localToWorldMatrix, materials,
                        pack, spec, textureCache);
                }

                triangleCount = builder.TriangleCount;
                string id = pack.Id + "_" + spec.File;
                Mesh mesh = EdgePalsVisualsContent.SaveMesh(builder.ToMesh(id, new Vector3(0.5f, 20f, 0.5f)),
                    PropMeshFolder + "/" + pack.Id + "/" + id + ".asset");

                return SavePropPrefab(id, mesh, spec);
            }
            finally
            {
                Object.DestroyImmediate(instance);
                foreach (Texture2D readable in textureCache.Values)
                {
                    if (readable != null)
                    {
                        Object.DestroyImmediate(readable);
                    }
                }
            }
        }

        private static void AppendSource(EdgePalsMeshBuilder builder, Mesh mesh, Matrix4x4 transform, Material[] materials,
            PackSpec pack, PropSpec spec, Dictionary<Texture, Texture2D> textureCache)
        {
            Matrix4x4 normalMatrix = transform.inverse.transpose;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            var remap = new int[vertices.Length];

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                Material material = sub < materials.Length ? materials[sub] : null;
                Color baseColor = ReadBaseColor(material);
                Texture2D texture = ReadableTexture(material, textureCache) ?? PackTexture(pack, textureCache);

                for (int i = 0; i < remap.Length; i++)
                {
                    remap[i] = -1;
                }

                int[] triangles = mesh.GetTriangles(sub);
                for (int t = 0; t < triangles.Length; t++)
                {
                    int source = triangles[t];
                    if (remap[source] < 0)
                    {
                        Vector3 position = transform.MultiplyPoint3x4(vertices[source]);
                        Color color = baseColor;
                        if (texture != null && uvs.Length == vertices.Length)
                        {
                            color *= texture.GetPixelBilinear(uvs[source].x, uvs[source].y);
                        }

                        color = Recolour(color, pack.Remap);
                        float heightFraction = spec.Height > 0f ? Mathf.Clamp01(position.y / spec.Height) : 0f;
                        float sway = spec.Kind == PropKind.Tree
                            ? spec.TopSway * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, heightFraction))
                            : spec.TopSway * heightFraction;

                        Vector3 normal = normals.Length == vertices.Length ? normals[source] : Vector3.up;
                        remap[source] = builder.AddVertex(position, normalMatrix.MultiplyVector(normal).normalized,
                            EdgePalsMeshBuilder.Paint(color, sway),
                            uvs.Length == vertices.Length ? uvs[source] : Vector2.zero);
                    }
                }

                for (int t = 0; t < triangles.Length; t += 3)
                {
                    builder.AddTriangleRaw(remap[triangles[t]], remap[triangles[t + 1]], remap[triangles[t + 2]]);
                }
            }
        }

        private static Color ReadBaseColor(Material material)
        {
            if (material == null)
            {
                return Color.white;
            }

            if (material.HasProperty("_BaseColor"))
            {
                return material.GetColor("_BaseColor");
            }

            return material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
        }

        /// <summary>A CPU-readable copy of the material's colour texture, read straight from its PNG.</summary>
        private static Texture2D ReadableTexture(Material material, Dictionary<Texture, Texture2D> cache)
        {
            if (material == null)
            {
                return null;
            }

            Texture source = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.mainTexture;
            if (source == null)
            {
                return null;
            }

            if (cache.TryGetValue(source, out Texture2D cached))
            {
                return cached;
            }

            Texture2D readable = null;
            string path = AssetDatabase.GetAssetPath(source);
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!readable.LoadImage(File.ReadAllBytes(path)))
                {
                    Object.DestroyImmediate(readable);
                    readable = null;
                }
            }

            cache[source] = readable;
            return readable;
        }

        /// <summary>
        /// The pack's own colour texture, for models whose imported material did not pick it up
        /// (atlas packs like KayKit put every colour in one texture, so without it all props bake white).
        /// </summary>
        private static Texture2D PackTexture(PackSpec pack, Dictionary<Texture, Texture2D> cache)
        {
            if (pack.TextureFilesInZip.Length == 0)
            {
                return null;
            }

            string path = ThirdPartyRoot + "/" + pack.Id + "/Models/Textures/" + Path.GetFileName(pack.TextureFilesInZip[0]);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                return null;
            }

            if (cache.TryGetValue(texture, out Texture2D cached))
            {
                return cached;
            }

            var readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!readable.LoadImage(File.ReadAllBytes(path)))
            {
                Object.DestroyImmediate(readable);
                readable = null;
            }

            cache[texture] = readable;
            return readable;
        }

        /// <summary>Moves a pack colour onto the matching Sunny Toybox colour, keeping its relative brightness.</summary>
        private static Color Recolour(Color color, ColorRemap[] remaps)
        {
            if (remaps == null)
            {
                return color;
            }

            Color.RGBToHSV(color, out float h, out float s, out float v);
            float hue = h * 360f;

            foreach (ColorRemap remap in remaps)
            {
                bool matches = remap.GreysOnly
                    ? s < 0.15f
                    : s >= 0.15f && (remap.HueMin <= remap.HueMax
                        ? hue >= remap.HueMin && hue < remap.HueMax
                        : hue >= remap.HueMin || hue < remap.HueMax);

                if (!matches)
                {
                    continue;
                }

                Color.RGBToHSV(remap.Target, out float th, out float ts, out float tv);
                float value = Mathf.Clamp01(tv + (v - remap.ReferenceValue) * 0.6f);
                return Color.HSVToRGB(th, ts, value);
            }

            return color;
        }

        private static GameObject SavePropPrefab(string id, Mesh mesh, PropSpec spec)
        {
            string path = PropPrefabFolder + "/P_" + id + ".prefab";
            var root = new GameObject("P_" + id);
            try
            {
                Material material = EdgePalsVisualsContent.GetMaterial(spec.IsFoliage
                    ? EdgePalsVisualsContent.FoliageMaterial
                    : EdgePalsVisualsContent.VertexColorMaterial);
                EdgePalsVisualsContent.SetVisual(root, mesh, material, true);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // -----------------------------------------------------------------
        // Prop set and licences
        // -----------------------------------------------------------------

        private static void UpdatePropSet(PackSpec pack, List<PropEntry> packEntries)
        {
            var set = AssetDatabase.LoadAssetAtPath<PropSet>(MeadowPropSetPath);
            if (set == null)
            {
                EdgePalsVisualsContent.EnsureFolder(Path.GetDirectoryName(MeadowPropSetPath).Replace('\\', '/'));
                set = ScriptableObject.CreateInstance<PropSet>();
                AssetDatabase.CreateAsset(set, MeadowPropSetPath);
            }

            // Keep other packs' entries; replace this pack's.
            string prefix = PropPrefabFolder + "/P_" + pack.Id + "_";
            var merged = new List<PropEntry>();
            foreach (PropEntry entry in set.Entries)
            {
                if (entry != null && entry.prefab != null && !AssetDatabase.GetAssetPath(entry.prefab).StartsWith(prefix))
                {
                    merged.Add(entry);
                }
            }

            merged.AddRange(packEntries);
            set.SetEntries(merged);
            EditorUtility.SetDirty(set);
        }

        private static void RecordLicense(PackSpec pack, int modelCount)
        {
            string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", LicensesPath));
            var lines = new List<string>(File.Exists(fullPath) ? File.ReadAllLines(fullPath) : new string[0]);

            string row = "| " + pack.DisplayName + " | " + pack.Author + " | " + pack.SourceUrl + " | " + pack.License +
                         " | " + System.DateTime.Now.ToString("yyyy-MM-dd") + " | " + modelCount +
                         " models (see Assets/ThirdParty/" + pack.Id + "/Models) | Recoloured and baked into EdgePals props |";

            int existing = lines.FindIndex(l => l.StartsWith("| " + pack.DisplayName + " |"));
            if (existing >= 0)
            {
                lines[existing] = row;
            }
            else
            {
                lines.RemoveAll(l => l.StartsWith("| *(none yet)*"));
                lines.Add(row);
            }

            File.WriteAllText(fullPath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            AssetDatabase.ImportAsset(LicensesPath);
        }
    }
}
