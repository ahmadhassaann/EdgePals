using System.Diagnostics;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// P16: compiles the game's shader variants up front, while the loading screen is showing,
    /// so the first coin sparkle, power-up glow or new world does not stall a frame while the
    /// GPU driver compiles a shader. The collection is generated from every EdgePals material
    /// (Tools > EdgePals > Build > Build Shader Warm-up).
    ///
    /// On OpenGL ES this removes first-use hitches completely. On Vulkan Unity only pre-creates
    /// the shader programs (the full pipeline state still finishes on first draw), so some
    /// first-use cost can remain; it is measured on the Vivo Y20 in the performance report.
    /// </summary>
    public static class ShaderWarmup
    {
        /// <summary>Milliseconds the last warm-up took (0 when skipped).</summary>
        public static long LastMilliseconds { get; private set; }

        public static void Run(ShaderVariantCollection collection)
        {
            if (collection == null || collection.isWarmedUp)
            {
                return;
            }

            var watch = Stopwatch.StartNew();
            collection.WarmUp();
            LastMilliseconds = watch.ElapsedMilliseconds;
            GameLog.Info("Shader warm-up: " + collection.shaderCount + " shaders, " + collection.variantCount + " variants in " +
                         LastMilliseconds + " ms.");
        }
    }
}
