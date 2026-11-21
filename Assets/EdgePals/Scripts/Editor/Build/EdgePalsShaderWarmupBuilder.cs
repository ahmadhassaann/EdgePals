using System.Collections.Generic;
using EdgePals.Data;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P16: builds the shader warm-up collection from every EdgePals material: one variant per
    /// material (its shader, the URP forward pass and the material's own keywords). The game
    /// compiles them during the loading screen (<see cref="EdgePals.Core.ShaderWarmup"/>).
    /// </summary>
    public static class EdgePalsShaderWarmupBuilder
    {
        public const string CollectionPath = "Assets/EdgePals/Data/ShaderWarmup.shadervariants";
        private const string GameConfigPath = "Assets/EdgePals/Data/GameConfig.asset";

        [MenuItem("Tools/EdgePals/Build/Build Shader Warm-up", priority = 121)]
        public static ShaderVariantCollection Build()
        {
            var collection = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(CollectionPath);
            if (collection == null)
            {
                collection = new ShaderVariantCollection();
                AssetDatabase.CreateAsset(collection, CollectionPath);
            }

            collection.Clear();
            var seen = new HashSet<string>();
            int materials = 0;
            int skipped = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/EdgePals", "Assets/TextMesh Pro" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material == null || material.shader == null || !material.shader.isSupported)
                {
                    continue;
                }

                materials++;
                string[] keywords = material.shaderKeywords;
                string key = material.shader.name + "|" + string.Join(" ", keywords);
                if (!seen.Add(key))
                {
                    continue;
                }

                // SRP shaders use the ScriptableRenderPipeline pass type; UI and TMP shaders the normal one.
                if (!TryAdd(collection, material.shader, PassType.ScriptableRenderPipeline, keywords) &&
                    !TryAdd(collection, material.shader, PassType.Normal, keywords))
                {
                    skipped++;
                }
            }

            EditorUtility.SetDirty(collection);
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config != null)
            {
                config.EditorSetShaderWarmup(collection);
                EditorUtility.SetDirty(config);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Shader warm-up: " + collection.shaderCount + " shaders, " + collection.variantCount +
                      " variants from " + materials + " materials (" + skipped + " could not be added).");
            return collection;
        }

        private static bool TryAdd(ShaderVariantCollection collection, Shader shader, PassType pass, string[] keywords)
        {
            try
            {
                collection.Add(new ShaderVariantCollection.ShaderVariant(shader, pass, keywords));
                return true;
            }
            catch (System.ArgumentException)
            {
                return false;
            }
        }
    }
}
