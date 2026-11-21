using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P16: drops shader variants for features EdgePals never uses, at build time. URP already
    /// strips by its pipeline-asset settings; this removes what is left: baked lightmaps (the
    /// scenes have none), shadow cascades (every tier uses one), screen-space occlusion, decals,
    /// light layers and cookies, Forward+ clustering and the rendering debugger. Fewer variants
    /// mean a smaller build, less shader memory and faster first draws.
    ///
    /// Conservative on purpose: only keywords for features that are switched off in every
    /// EdgePals pipeline asset are listed. Logs how many variants it removed.
    /// </summary>
    public sealed class EdgePalsShaderStripper : IPreprocessShaders
    {
        private static readonly string[] UnusedKeywords =
        {
            "LIGHTMAP_ON", "DIRLIGHTMAP_COMBINED", "DYNAMICLIGHTMAP_ON", "LIGHTMAP_SHADOW_MIXING", "SHADOWS_SHADOWMASK",
            "_MAIN_LIGHT_SHADOWS_CASCADE", "_SCREEN_SPACE_OCCLUSION", "_DBUFFER_MRT1", "_DBUFFER_MRT2", "_DBUFFER_MRT3",
            "_LIGHT_LAYERS", "_LIGHT_COOKIES", "_FORWARD_PLUS", "_CLUSTER_LIGHT_LOOP", "DEBUG_DISPLAY", "PROBE_VOLUMES_L1",
            "PROBE_VOLUMES_L2"
        };

        private static int _removed;
        private static int _kept;

        public int callbackOrder => 10;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            var keywords = new List<ShaderKeyword>(UnusedKeywords.Length);
            for (int k = 0; k < UnusedKeywords.Length; k++)
            {
                keywords.Add(new ShaderKeyword(shader, UnusedKeywords[k]));
            }

            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet set = data[i].shaderKeywordSet;
                for (int k = 0; k < keywords.Count; k++)
                {
                    if (set.IsEnabled(keywords[k]))
                    {
                        data.RemoveAt(i);
                        _removed++;
                        break;
                    }
                }
            }

            _kept += data.Count;
        }

        /// <summary>Variants removed and kept since the last <see cref="ResetCounts"/>.</summary>
        public static string Describe()
        {
            return _removed + " shader variants stripped, " + _kept + " compiled";
        }

        public static void ResetCounts()
        {
            _removed = 0;
            _kept = 0;
        }
    }
}
