using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>The shape of the ground beside the track, per world (P06).</summary>
    public enum GroundProfile
    {
        /// <summary>Grassy verges rising gently on both sides (Sunny Meadow).</summary>
        MeadowVerge = 0,

        /// <summary>Meadow verge on the left; on the right a narrow bank, then a river, then the far bank.</summary>
        RiverRight = 1,

        /// <summary>A raised causeway: a narrow bank by each fence, then a low channel (lava) on both sides, then rocky banks.</summary>
        ChannelBothSides = 2
    }

    /// <summary>
    /// Ground height beside the track for each <see cref="GroundProfile"/>. Shared by the editor
    /// tools that build the scenery meshes and by everything placing props on them at runtime,
    /// so props always sit exactly on the ground (or float on the water).
    /// </summary>
    public static class WorldGround
    {
        /// <summary>Distance from the track centre to the fence line.</summary>
        public const float TrackEdge = 4.5f;

        /// <summary>The river's near shore, where the narrow bank beside the fence drops into the water.</summary>
        public const float RiverNearShore = 6.2f;

        /// <summary>The river's far shore.</summary>
        public const float RiverFarShore = 24f;

        /// <summary>Water surface height.</summary>
        public const float WaterLevel = -0.35f;

        /// <summary>Where the causeway's bank drops into the channel (ChannelBothSides).</summary>
        public const float ChannelNearShore = 6.0f;

        /// <summary>The channel's far side.</summary>
        public const float ChannelFarShore = 13.5f;

        /// <summary>Channel surface height: well below the path, so the lava is always beside and below it.</summary>
        public const float ChannelLevel = -1.1f;

        public static float Height(GroundProfile profile, float x, float z)
        {
            if (profile == GroundProfile.RiverRight && x > 0f)
            {
                return RiverRightHeight(x, z);
            }

            if (profile == GroundProfile.ChannelBothSides)
            {
                return ChannelHeight(x, z);
            }

            return MeadowGround.VergeHeight(x, z);
        }

        /// <summary>Either side of a causeway segment. Props standing in the channel float on its surface.</summary>
        public static float ChannelHeight(float x, float z)
        {
            float d = Mathf.Abs(x);
            if (d <= ChannelNearShore - 0.9f)
            {
                return 0.04f;
            }

            if (d <= ChannelNearShore)
            {
                return Mathf.Lerp(0.04f, ChannelLevel, Mathf.InverseLerp(ChannelNearShore - 0.9f, ChannelNearShore, d));
            }

            if (d <= ChannelFarShore)
            {
                return ChannelLevel;
            }

            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ChannelFarShore, ChannelFarShore + 6f, d));
            return Mathf.Lerp(ChannelLevel, MeadowGround.VergeHeight(x, z) + 0.8f, rise);
        }

        /// <summary>Right-hand side of a river segment. Props standing in the river float on the surface.</summary>
        public static float RiverRightHeight(float x, float z)
        {
            if (x <= RiverNearShore - 0.8f)
            {
                return 0.04f;
            }

            if (x <= RiverNearShore)
            {
                return Mathf.Lerp(0.04f, WaterLevel, Mathf.InverseLerp(RiverNearShore - 0.8f, RiverNearShore, x));
            }

            if (x <= RiverFarShore)
            {
                return WaterLevel;
            }

            // The far bank rises out of the water into gentle hills, matching the meadow's wave.
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RiverFarShore, RiverFarShore + 8f, x));
            return Mathf.Lerp(WaterLevel, MeadowGround.VergeHeight(x, z) + 0.6f, rise);
        }
    }
}
