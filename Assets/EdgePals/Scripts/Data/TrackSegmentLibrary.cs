using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>One reusable segment prefab, tagged with the difficulty tier it belongs to.</summary>
    [Serializable]
    public struct SegmentEntry
    {
        [Tooltip("Prefab carrying a TrackSegmentAuthoring component.")]
        public GameObject prefab;

        [Tooltip("Which phase of a race this segment is suitable for.")]
        public SegmentDifficulty difficulty;

        public bool IsValid => prefab != null;
    }

    /// <summary>
    /// The pool of segments every track is assembled from.
    ///
    /// Tracks reference tiers, not specific segments, so adding a new Moderate segment here
    /// immediately enriches every existing track without editing any of them.
    /// </summary>
    [CreateAssetMenu(fileName = "TrackSegmentLibrary", menuName = "EdgePals/Track/Segment Library", order = 13)]
    public sealed class TrackSegmentLibrary : ScriptableObject
    {
        [Tooltip("Every reusable segment available to the track builder.")]
        [SerializeField]
        private List<SegmentEntry> segments = new List<SegmentEntry>();

        public IReadOnlyList<SegmentEntry> Segments => segments;

        /// <summary>
        /// Fills <paramref name="results"/> with every valid segment of the given difficulty.
        /// The caller supplies the list so this allocates nothing per call.
        /// </summary>
        public void GetSegmentsOfDifficulty(SegmentDifficulty difficulty, List<GameObject> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            for (int i = 0; i < segments.Count; i++)
            {
                SegmentEntry entry = segments[i];
                if (entry.IsValid && entry.difficulty == difficulty)
                {
                    results.Add(entry.prefab);
                }
            }
        }

        /// <summary>Used by the setup tool when generating the library from code.</summary>
        public void SetSegments(List<SegmentEntry> newSegments)
        {
            segments = newSegments ?? new List<SegmentEntry>();
        }
    }
}
