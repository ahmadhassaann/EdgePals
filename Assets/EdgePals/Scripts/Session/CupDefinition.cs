using System.Collections.Generic;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Session
{
    /// <summary>What a racer takes home from a cup. Everyone gets something.</summary>
    public enum TrophyTier
    {
        /// <summary>4th or lower overall: a participation ribbon.</summary>
        Ribbon = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3
    }

    /// <summary>
    /// A Grand Prix cup: three rounds, each a track in a different world, with points per
    /// place carried over between rounds (00_MASTER_PLAN.md section 3.1).
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Session/Cup", fileName = "Cup_New")]
    public sealed class CupDefinition : ScriptableObject
    {
        [Tooltip("Stable id for save data and unlocks, e.g. 'sunny_cup'. Never rename once shipped.")]
        [SerializeField]
        private string cupId = "cup";

        [Tooltip("Localisation key for the cup's name (P10).")]
        [SerializeField]
        private string nameKey = "cup.name";

        [Tooltip("Name used until localisation exists.")]
        [SerializeField]
        private string displayName = "Cup";

        [Tooltip("Menu and podium icon (P10).")]
        [SerializeField]
        private Sprite icon;

        [Tooltip("The rounds, in order. Three in every shipped cup.")]
        [SerializeField]
        private List<TrackDefinition> rounds = new List<TrackDefinition>();

        [Tooltip("Points for 1st, 2nd, 3rd, 4th... in each round.")]
        [SerializeField]
        private int[] pointsTable = { 10, 7, 5, 3 };

        [Tooltip("Extra points in a round for collecting every star on the track.")]
        [SerializeField]
        [Min(0)]
        private int allStarsBonus = 1;

        [Tooltip("Cup id that must be completed first. Empty: unlocked from the start.")]
        [SerializeField]
        private string requiresCupId = string.Empty;

        [Tooltip("Overall place needed for Gold, Silver and Bronze. Anything lower earns the ribbon.")]
        [SerializeField]
        private int[] trophyPlaces = { 1, 2, 3 };

        public string CupId => cupId;
        public string NameKey => nameKey;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public IReadOnlyList<TrackDefinition> Rounds => rounds;
        public int RoundCount => rounds.Count;
        public int AllStarsBonus => allStarsBonus;
        public string RequiresCupId => requiresCupId;

        /// <summary>Points for a place (1 = winner). Places beyond the table score nothing.</summary>
        public int PointsFor(int place)
        {
            return PointsTable.For(pointsTable, place);
        }

        /// <summary>The trophy for an overall cup place (1 = winner).</summary>
        public TrophyTier TrophyFor(int overallPlace)
        {
            if (trophyPlaces != null && trophyPlaces.Length >= 3)
            {
                if (overallPlace <= trophyPlaces[0]) return TrophyTier.Gold;
                if (overallPlace <= trophyPlaces[1]) return TrophyTier.Silver;
                if (overallPlace <= trophyPlaces[2]) return TrophyTier.Bronze;
            }

            return TrophyTier.Ribbon;
        }

        public int[] PointsTableCopy() => (int[])pointsTable.Clone();

#if UNITY_EDITOR
        public void EditorSetup(string id, string name, List<TrackDefinition> roundTracks, string requires)
        {
            cupId = id;
            nameKey = "cup." + id + ".name";
            displayName = name;
            rounds = roundTracks ?? new List<TrackDefinition>();
            requiresCupId = requires ?? string.Empty;
        }
#endif
    }

    /// <summary>The shared points lookup, also used for Single Race results.</summary>
    public static class PointsTable
    {
        /// <summary>The default Grand Prix table: 10, 7, 5, 3.</summary>
        public static readonly int[] Default = { 10, 7, 5, 3 };

        public static int For(int[] table, int place)
        {
            int[] t = table ?? Default;
            return place >= 1 && place <= t.Length ? t[place - 1] : 0;
        }
    }
}
