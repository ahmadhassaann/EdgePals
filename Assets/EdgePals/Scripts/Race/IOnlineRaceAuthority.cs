using System.Collections.Generic;

namespace EdgePals.Race
{
    /// <summary>One racer's official result in an online race, decided by the host (P11).</summary>
    public struct OnlinePlacing
    {
        /// <summary>Race slot (the same on every phone).</summary>
        public int RacerId;

        public int Position;
        public bool Finished;
        public float FinishTime;
        public float Distance;
        public int ObstacleHits;
        public RacerStats Stats;
    }

    /// <summary>
    /// The online room's say over a race (P11): when it ends and the official placings, so
    /// every phone shows identical standings. Implemented by the network layer; offline races
    /// have none.
    /// </summary>
    public interface IOnlineRaceAuthority
    {
        /// <summary>Fills <paramref name="placings"/> once the host's result is known; false until then.</summary>
        bool TryGetPlacings(List<OnlinePlacing> placings);
    }
}
