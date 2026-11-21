using System.Collections.Generic;

namespace EdgePals.Session
{
    /// <summary>One racer's running cup total.</summary>
    public sealed class CupEntry
    {
        public int RacerId;
        public string DisplayName;
        public bool IsPlayer;
        public int Points;

        /// <summary>Place in the most recent round (1 = won it). The tie-break.</summary>
        public int LastRoundPlace = int.MaxValue;

        /// <summary>Points per round, for the standings card.</summary>
        public readonly List<int> RoundPoints = new List<int>(3);
    }

    /// <summary>
    /// Cumulative Grand Prix points across a cup's rounds. Pure data, unit-tested.
    ///
    /// Racers are identified by racer id (the race slot), which is the same in every round.
    /// Ranking: most points first; a tie goes to the better finish in the latest round; a tie
    /// even there keeps racer-id order, so the table never flickers.
    /// </summary>
    public sealed class CupStandings
    {
        private readonly List<CupEntry> _entries = new List<CupEntry>(4);
        private readonly List<CupEntry> _ranked = new List<CupEntry>(4);

        public int RoundsPlayed { get; private set; }

        /// <summary>Every racer, best first.</summary>
        public IReadOnlyList<CupEntry> Ranked
        {
            get
            {
                Rank();
                return _ranked;
            }
        }

        public CupEntry Find(int racerId)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].RacerId == racerId)
                {
                    return _entries[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Adds one round. <paramref name="places"/>[i] is racer i's finishing place in that round;
        /// <paramref name="bonus"/>[i] is extra points (e.g. collecting every star), or null.
        /// Returns the points each racer earned this round.
        /// </summary>
        public int[] AddRound(IReadOnlyList<int> racerIds, IReadOnlyList<int> places, IReadOnlyList<string> names,
            IReadOnlyList<bool> isPlayer, int[] pointsTable, IReadOnlyList<int> bonus)
        {
            var earned = new int[racerIds.Count];
            for (int i = 0; i < racerIds.Count; i++)
            {
                CupEntry entry = Find(racerIds[i]);
                if (entry == null)
                {
                    entry = new CupEntry { RacerId = racerIds[i] };
                    _entries.Add(entry);
                }

                entry.DisplayName = names != null && i < names.Count ? names[i] : entry.DisplayName;
                entry.IsPlayer = isPlayer != null && i < isPlayer.Count && isPlayer[i];
                int points = PointsTable.For(pointsTable, places[i]) + (bonus != null && i < bonus.Count ? bonus[i] : 0);
                entry.Points += points;
                entry.RoundPoints.Add(points);
                entry.LastRoundPlace = places[i];
                earned[i] = points;
            }

            RoundsPlayed++;
            return earned;
        }

        /// <summary>Overall place of a racer, 1 = leading.</summary>
        public int PlaceOf(int racerId)
        {
            Rank();
            for (int i = 0; i < _ranked.Count; i++)
            {
                if (_ranked[i].RacerId == racerId)
                {
                    return i + 1;
                }
            }

            return _ranked.Count + 1;
        }

        private void Rank()
        {
            _ranked.Clear();
            _ranked.AddRange(_entries);

            // Insertion sort: four entries, stable, no comparer allocation.
            for (int i = 1; i < _ranked.Count; i++)
            {
                CupEntry item = _ranked[i];
                int j = i - 1;
                while (j >= 0 && IsBetter(item, _ranked[j]))
                {
                    _ranked[j + 1] = _ranked[j];
                    j--;
                }

                _ranked[j + 1] = item;
            }
        }

        private static bool IsBetter(CupEntry a, CupEntry b)
        {
            if (a.Points != b.Points)
            {
                return a.Points > b.Points;
            }

            if (a.LastRoundPlace != b.LastRoundPlace)
            {
                return a.LastRoundPlace < b.LastRoundPlace;
            }

            return a.RacerId < b.RacerId;
        }
    }
}
