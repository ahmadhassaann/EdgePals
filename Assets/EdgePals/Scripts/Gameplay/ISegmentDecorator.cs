using System.Collections.Generic;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Optional add-on for <see cref="TrackStreamer"/>: gets a chance to spawn extra purely
    /// visual objects (scenery props) when a segment streams in. Anything it adds to the
    /// spawned list is released back to the pool together with the segment.
    ///
    /// Must never spawn anything with gameplay colliders - the track validator does not see it.
    /// </summary>
    public interface ISegmentDecorator
    {
        /// <summary>Called once before the race, so prefabs can be pre-warmed in the pool.</summary>
        void Prewarm(PrefabPool pool, TrackPlan plan, int trackSeed);

        /// <summary>Called right after a segment and its obstacles have been spawned.</summary>
        void Decorate(int planIndex, PlannedSegment segment, PrefabPool pool, Transform parent, List<GameObject> spawned);
    }
}
