using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>How a prop gets into the world.</summary>
    public enum PropPlacementMode
    {
        /// <summary>
        /// Merged into each track segment's scenery meshes by the editor tooling. Costs no
        /// draw calls of its own - the right choice for the many small and medium props.
        /// </summary>
        BakedIntoSegment = 0,

        /// <summary>
        /// Spawned from the shared pool when a segment streams in, chosen per race by the
        /// track seed. One draw each, so keep these few: flags, signs, special landmarks.
        /// </summary>
        RuntimePooled = 1
    }

    public enum PropSide
    {
        Both = 0,
        Left = 1,
        Right = 2
    }

    /// <summary>One kind of prop and where it may stand.</summary>
    [Serializable]
    public sealed class PropEntry
    {
        [Tooltip("The prop prefab (Prefabs/Environment/Props/P_*). Its mesh is baked or spawned as is.")]
        public GameObject prefab;

        [Tooltip("Relative chance of being picked against the other entries with the same placement mode.")]
        [Min(0f)]
        public float weight = 1f;

        [Tooltip("Baked into the segment scenery (cheap, most props) or spawned at runtime (few hero props).")]
        public PropPlacementMode placement = PropPlacementMode.BakedIntoSegment;

        [Tooltip("Which side of the track it may stand on.")]
        public PropSide side = PropSide.Both;

        [Tooltip("Closest it may stand to the fence line, in metres. Never zero: props must never touch the lanes.")]
        [Min(0.3f)]
        public float minDistance = 0.6f;

        [Tooltip("Furthest from the fence line, in metres.")]
        [Min(0.5f)]
        public float maxDistance = 8f;

        [Tooltip("Radius kept clear around this prop, so props do not overlap.")]
        [Min(0.1f)]
        public float clearance = 0.8f;

        [Tooltip("Random uniform scale range.")]
        public Vector2 scaleRange = new Vector2(0.9f, 1.15f);

        [Tooltip("Rotate randomly around the vertical axis.")]
        public bool randomYaw = true;

        [Tooltip("Sways in the wind (baked into the foliage mesh with the foliage shader).")]
        public bool isFoliage;
    }

    /// <summary>
    /// The scenery palette of one world: which props line its track, how densely, and where.
    /// Read by the editor dressing tools (baked props) and by <see cref="PropScatterer"/>
    /// (runtime props). Placement is fully seeded, so a track always looks the same.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Prop Set", fileName = "PropSet_World")]
    public sealed class PropSet : ScriptableObject
    {
        [Tooltip("Every prop this world can use.")]
        [SerializeField]
        private List<PropEntry> entries = new List<PropEntry>();

        [Tooltip("Baked props per side of each 30m segment. Budget: they are merged into two meshes, " +
                 "so this costs triangles, not draw calls.")]
        [SerializeField]
        [Range(0, 40)]
        private int bakedPerSide = 11;

        [Tooltip("Runtime props per segment (both sides together). Each costs one draw call - keep it small.")]
        [SerializeField]
        [Range(0, 6)]
        private int runtimePerSegment = 1;

        [Tooltip("Tries per prop to find a free spot before giving up on it.")]
        [SerializeField]
        [Range(1, 20)]
        private int placementAttempts = 8;

        [Tooltip("Also keep a few of the generated blossom trees, for pink accents the packs do not have.")]
        [SerializeField]
        private bool keepGeneratedBlossomTrees = true;

        [Tooltip("Shape of the ground props stand on (P06): meadow verges, or a river on the right-hand side.")]
        [SerializeField]
        private GroundProfile groundProfile = GroundProfile.MeadowVerge;

        public IReadOnlyList<PropEntry> Entries => entries;
        public int BakedPerSide => bakedPerSide;
        public int RuntimePerSegment => runtimePerSegment;
        public int PlacementAttempts => placementAttempts;
        public bool KeepGeneratedBlossomTrees => keepGeneratedBlossomTrees;
        public GroundProfile GroundProfile => groundProfile;

        /// <summary>Replaces the entries. Used by the import tooling.</summary>
        public void SetEntries(List<PropEntry> newEntries)
        {
            entries = newEntries ?? new List<PropEntry>();
        }

        /// <summary>Density and ground settings. Used by the world tooling.</summary>
        public void SetLayout(int baked, int runtime, bool blossomTrees, GroundProfile ground)
        {
            bakedPerSide = baked;
            runtimePerSegment = runtime;
            keepGeneratedBlossomTrees = blossomTrees;
            groundProfile = ground;
        }

        public bool HasAny(PropPlacementMode mode)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].prefab != null && entries[i].placement == mode && entries[i].weight > 0f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
