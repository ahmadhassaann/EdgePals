using System.Collections.Generic;

namespace EdgePals.Race
{
    /// <summary>
    /// Works out who is in which place, from where the pets actually are.
    ///
    /// Positions are never invented or nudged. A racer is ahead because it has covered more
    /// ground, or because it crossed the line sooner - nothing else. That matters twice over:
    /// a child can see why they are third and what to do about it, and the ranking stays
    /// meaningful as a measurement once the Edge Computing experiments start reading it.
    ///
    /// The sort is an insertion sort over a pre-allocated array. With four racers that beats
    /// List.Sort outright and, unlike it, allocates nothing and needs no comparer object - so
    /// this can run every frame on a Vivo Y20 without producing a byte of garbage.
    /// </summary>
    public static class RaceStandings
    {
        /// <summary>
        /// Ranks <paramref name="participants"/> into <paramref name="sorted"/> and writes
        /// each one's <see cref="RaceParticipant.Position"/>.
        ///
        /// The order is: finishers first, by finish time; then everyone still running, by
        /// distance covered. Ties keep their registration order, so a photo finish that even
        /// sub-frame timing cannot separate still resolves the same way every frame instead
        /// of flickering between two pets.
        /// </summary>
        public static void Rank(IReadOnlyList<RaceParticipant> participants, List<RaceParticipant> sorted)
        {
            if (participants == null || sorted == null)
            {
                return;
            }

            sorted.Clear();

            for (int i = 0; i < participants.Count; i++)
            {
                RaceParticipant candidate = participants[i];
                if (candidate == null)
                {
                    continue;
                }

                // Insertion: walk back over anything the candidate beats. Stopping at the
                // first one it does not beat is what keeps equal entries in the order they
                // were registered.
                int insertAt = sorted.Count;
                while (insertAt > 0 && IsAhead(candidate, sorted[insertAt - 1]))
                {
                    insertAt--;
                }

                sorted.Insert(insertAt, candidate);
            }

            for (int i = 0; i < sorted.Count; i++)
            {
                sorted[i].Position = i + 1;
            }
        }

        /// <summary>
        /// True when <paramref name="a"/> is strictly ahead of <paramref name="b"/>.
        ///
        /// Strictly matters: returning true for equal entries would make the insertion
        /// unstable and let two tied pets swap places every frame.
        /// </summary>
        public static bool IsAhead(RaceParticipant a, RaceParticipant b)
        {
            if (a.HasFinished && b.HasFinished)
            {
                return a.FinishTime < b.FinishTime;
            }

            // Anyone home beats anyone still running, whatever the distances say - a pet that
            // has crossed stops moving, and would otherwise be overtaken on the spot.
            if (a.HasFinished != b.HasFinished)
            {
                return a.HasFinished;
            }

            return a.DistanceTravelled > b.DistanceTravelled;
        }
    }
}
