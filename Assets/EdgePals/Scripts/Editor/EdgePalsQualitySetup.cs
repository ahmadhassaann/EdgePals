using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Creates the three quality levels EdgePals runs on - Low, Medium, High - each with its
    /// own URP asset, and points Unity's quality list at them. <see cref="EdgePals.Core.DeviceTierService"/>
    /// picks between them at runtime by name.
    ///
    /// All three URP assets start as copies of the template's Mobile_RPAsset, because it uses
    /// the renderer without SSAO: even the High tier is a phone tier, and the template's PC
    /// renderer is far too heavy for one. The template assets are left in place, untouched.
    ///
    /// Idempotent: running it again re-applies the values and changes nothing else.
    /// </summary>
    public static class EdgePalsQualitySetup
    {
        private const string SourceAssetPath = "Assets/Settings/Mobile_RPAsset.asset";
        private const string QualitySettingsPath = "ProjectSettings/QualitySettings.asset";

        private struct TierSpec
        {
            public string Name;
            public string AssetPath;
            public float RenderScale;
            public int Msaa;
            public bool Hdr;
            public bool Shadows;
            public int LegacyShadows;
        }

        private static readonly TierSpec[] Tiers =
        {
            new TierSpec
            {
                Name = "Low", AssetPath = "Assets/Settings/EdgePals_Low_RPAsset.asset",
                RenderScale = 0.85f, Msaa = 1, Hdr = false, Shadows = false, LegacyShadows = 0
            },
            new TierSpec
            {
                Name = "Medium", AssetPath = "Assets/Settings/EdgePals_Medium_RPAsset.asset",
                RenderScale = 1f, Msaa = 2, Hdr = false, Shadows = false, LegacyShadows = 0
            },
            new TierSpec
            {
                Name = "High", AssetPath = "Assets/Settings/EdgePals_High_RPAsset.asset",
                RenderScale = 1f, Msaa = 4, Hdr = false, Shadows = true, LegacyShadows = 2
            }
        };

        [MenuItem("Tools/EdgePals/Setup/Configure Quality Tiers (Low, Medium, High)", priority = 24)]
        public static void ConfigureQualityTiers()
        {
            var assets = new List<RenderPipelineAsset>(Tiers.Length);
            foreach (TierSpec tier in Tiers)
            {
                RenderPipelineAsset asset = GetOrCreatePipelineAsset(tier);
                if (asset == null)
                {
                    return;
                }

                assets.Add(asset);
            }

            ConfigureQualityLevels(assets);
            AssetDatabase.SaveAssets();

            Debug.Log("[EdgePals] Quality tiers configured: Low (no shadows, 0.85 scale, no MSAA), " +
                      "Medium (no shadows, 2x MSAA), High (1 soft shadow cascade, 4x MSAA). " +
                      "Android defaults to Low; DeviceTierService picks the real tier at runtime.");
        }

        private static RenderPipelineAsset GetOrCreatePipelineAsset(TierSpec tier)
        {
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(tier.AssetPath);
            if (asset == null)
            {
                if (!AssetDatabase.CopyAsset(SourceAssetPath, tier.AssetPath))
                {
                    Debug.LogError("[EdgePals] Could not copy " + SourceAssetPath + " to " + tier.AssetPath +
                                   ". Is the URP template asset missing?");
                    return null;
                }

                asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(tier.AssetPath);
            }

            var serialized = new SerializedObject(asset);
            SetFloat(serialized, "m_RenderScale", tier.RenderScale);
            SetInt(serialized, "m_MSAA", tier.Msaa);
            SetBool(serialized, "m_SupportsHDR", tier.Hdr);
            SetBool(serialized, "m_MainLightShadowsSupported", tier.Shadows);
            SetBool(serialized, "m_SoftShadowsSupported", tier.Shadows);
            SetInt(serialized, "m_ShadowCascadeCount", 1);
            SetFloat(serialized, "m_ShadowDistance", tier.Shadows ? 40f : 0f);
            SetBool(serialized, "m_AdditionalLightShadowsSupported", false);

            // Soft particles and screen-space effects need the depth/opaque textures; no tier
            // pays for them.
            SetBool(serialized, "m_RequireDepthTexture", false);
            SetBool(serialized, "m_RequireOpaqueTexture", false);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void ConfigureQualityLevels(List<RenderPipelineAsset> assets)
        {
            Object qualityObject = AssetDatabase.LoadAllAssetsAtPath(QualitySettingsPath)[0];
            var serialized = new SerializedObject(qualityObject);
            SerializedProperty levels = serialized.FindProperty("m_QualitySettings");

            bool alreadyTiered = levels.arraySize == Tiers.Length &&
                                 levels.GetArrayElementAtIndex(0).FindPropertyRelative("name").stringValue == "Low";

            if (!alreadyTiered)
            {
                // The template has [Mobile, PC]. Duplicating Mobile gives [Mobile, Mobile, PC],
                // which becomes [Low, Medium, High] with each level's other settings (LOD bias,
                // texture quality and so on) inherited from the nearest template level.
                while (levels.arraySize < Tiers.Length)
                {
                    levels.InsertArrayElementAtIndex(0);
                }

                while (levels.arraySize > Tiers.Length)
                {
                    levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
                }
            }

            for (int i = 0; i < Tiers.Length; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = Tiers[i].Name;
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                level.FindPropertyRelative("shadows").intValue = Tiers[i].LegacyShadows;
                level.FindPropertyRelative("softParticles").boolValue = false;
                level.FindPropertyRelative("antiAliasing").intValue = 0;
            }

            // Android starts on Low until DeviceTierService has measured the device; desktop
            // (the development PC) starts on High.
            SerializedProperty defaults = serialized.FindProperty("m_PerPlatformDefaultQuality");
            if (defaults != null && defaults.isArray)
            {
                for (int i = 0; i < defaults.arraySize; i++)
                {
                    SerializedProperty pair = defaults.GetArrayElementAtIndex(i);
                    string platform = pair.FindPropertyRelative("first").stringValue;
                    SerializedProperty value = pair.FindPropertyRelative("second");
                    value.intValue = platform == "Standalone" ? 2 : platform == "Android" || platform == "iPhone" ? 0 : 1;
                }
            }

            SerializedProperty current = serialized.FindProperty("m_CurrentQuality");
            if (current != null)
            {
                current.intValue = 2;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(SerializedObject serialized, string property, float value)
        {
            SerializedProperty p = Find(serialized, property);
            if (p != null)
            {
                p.floatValue = value;
            }
        }

        private static void SetInt(SerializedObject serialized, string property, int value)
        {
            SerializedProperty p = Find(serialized, property);
            if (p != null)
            {
                p.intValue = value;
            }
        }

        private static void SetBool(SerializedObject serialized, string property, bool value)
        {
            SerializedProperty p = Find(serialized, property);
            if (p != null)
            {
                p.boolValue = value;
            }
        }

        private static SerializedProperty Find(SerializedObject serialized, string property)
        {
            SerializedProperty p = serialized.FindProperty(property);
            if (p == null)
            {
                Debug.LogWarning("[EdgePals] URP asset has no property '" + property + "' in this URP version. Skipped.");
            }

            return p;
        }
    }
}
