using System.Collections.Generic;
using EdgePals.Gameplay;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// Places a world's runtime "hero" props (flags, signs, landmarks) beside each segment as
    /// it streams in, from the shared pool. Positions come from the track seed and the
    /// segment's place in the race, so a track always looks the same; they also avoid the
    /// segment's baked props, which are recomputed here from the same seed the editor used.
    ///
    /// Plug it into the TrackStreamer's Segment Decorator field. Purely visual - props have no
    /// colliders and never stand on the lanes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropScatterer : MonoBehaviour, ISegmentDecorator
    {
        [Tooltip("The world's props. Only entries set to Runtime Pooled are spawned here.")]
        [SerializeField]
        private PropSet propSet;

        [Tooltip("Distance from the track centre to the fence line, in metres.")]
        [SerializeField]
        [Min(0f)]
        private float trackEdge = 4.5f;

        [Tooltip("Length of a track segment, in metres.")]
        [SerializeField]
        [Min(1f)]
        private float segmentLength = 30f;

        [Tooltip("P15: optional wobbler that makes these props bounce as the child's pet passes.")]
        [SerializeField]
        private PropWobbler wobbler;

        private readonly List<PropInstance> _placements = new List<PropInstance>(64);
        private int _trackSeed;

        public void Prewarm(PrefabPool pool, TrackPlan plan, int trackSeed)
        {
            _trackSeed = trackSeed;
            PrewarmSet(pool, propSet);

            // P06: every world on the track brings its own props.
            IReadOnlyList<EdgePals.Worlds.WorldTheme> worlds = plan != null ? plan.LegWorlds : null;
            for (int w = 0; worlds != null && w < worlds.Count; w++)
            {
                if (worlds[w] != null && worlds[w].PropSet != propSet)
                {
                    PrewarmSet(pool, worlds[w].PropSet);
                }
            }
        }

        private static void PrewarmSet(PrefabPool pool, PropSet set)
        {
            if (set == null)
            {
                return;
            }

            // Enough spares for the live window of segments.
            int spares = Mathf.Max(1, set.RuntimePerSegment) * 4;
            IReadOnlyList<PropEntry> entries = set.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                PropEntry entry = entries[i];
                if (entry != null && entry.prefab != null && entry.placement == PropPlacementMode.RuntimePooled)
                {
                    pool.Prewarm(entry.prefab, spares);
                }
            }
        }

        public void Decorate(int planIndex, PlannedSegment segment, PrefabPool pool, Transform parent, List<GameObject> spawned)
        {
            // Gateways are set pieces of their own; a world's segments use that world's props.
            PropSet set = segment.World != null && segment.World.PropSet != null ? segment.World.PropSet : propSet;
            if (segment.IsGateway || set == null || set.RuntimePerSegment <= 0 || !set.HasAny(PropPlacementMode.RuntimePooled))
            {
                return;
            }

            _placements.Clear();

            // The baked props first (same seed as the editor used for this segment prefab), so
            // runtime props are placed around them rather than on top of them.
            string prefabName = segment.Prefab != null ? segment.Prefab.name : string.Empty;
            PropPlacer.Generate(set, PropPlacementMode.BakedIntoSegment, SeedUtility.StableHash(prefabName),
                trackEdge, segmentLength, _placements);
            int bakedCount = _placements.Count;

            PropPlacer.Generate(set, PropPlacementMode.RuntimePooled, SeedUtility.Combine(_trackSeed, planIndex, 0x5CE7),
                trackEdge, segmentLength, _placements);

            for (int i = bakedCount; i < _placements.Count; i++)
            {
                PropInstance placement = _placements[i];
                Vector3 position = placement.Position + new Vector3(0f, 0f, segment.StartDistance);
                GameObject prop = pool.Get(placement.Entry.prefab, position, Quaternion.Euler(0f, placement.Yaw, 0f), parent);
                prop.transform.localScale = Vector3.one * placement.Scale;
                spawned.Add(prop);
                if (wobbler != null)
                {
                    wobbler.Track(prop.transform, placement.Scale);
                }
            }
        }
    }
}
