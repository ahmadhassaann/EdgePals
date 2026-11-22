using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Shape of the grassy verge beside the meadow track, shared by the editor tools that
    /// build the verge mesh and by anything placing props on it at runtime, so props always
    /// sit exactly on the ground.
    /// </summary>
    public static class MeadowGround
    {
        public const float SegmentLength = 30f;

        /// <summary>
        /// Verge height at segment-local (x, z). Depends on z only modulo the segment length,
        /// so every segment's edges meet whichever segment comes next.
        /// </summary>
        public static float VergeHeight(float x, float z)
        {
            float side = Mathf.Sign(x);
            float distance = Mathf.Abs(x);
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 36f, distance));
            float wave = 1.4f + 0.9f * Mathf.Sin((z / SegmentLength) * Mathf.PI * 2f + side * 1.3f);
            return rise * wave * 1.6f;
        }
    }
}
