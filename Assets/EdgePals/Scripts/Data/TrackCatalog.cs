using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// Every race track, by stable id. Cups and Single Race (P08) pick tracks from here; the
    /// validator and the budget tests run every track in it.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Track/Track Catalog", fileName = "TrackCatalog")]
    public sealed class TrackCatalog : ScriptableObject
    {
        [Tooltip("All tracks. Ids must be unique and never renamed once shipped (save data uses them).")]
        [SerializeField]
        private List<TrackDefinition> tracks = new List<TrackDefinition>();

        public IReadOnlyList<TrackDefinition> Tracks => tracks;

        public TrackDefinition Find(string trackId)
        {
            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i] != null && tracks[i].TrackId == trackId)
                {
                    return tracks[i];
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<TrackDefinition> allTracks)
        {
            tracks = allTracks ?? new List<TrackDefinition>();
        }
#endif
    }
}
