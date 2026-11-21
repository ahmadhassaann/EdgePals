using EdgePals.Race;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>Everything one race earned (P12). Shown on the results screen.</summary>
    public struct RaceReward
    {
        /// <summary>Coins the pet picked up in the race (power-up multipliers included).</summary>
        public int CollectedCoins;

        /// <summary>Bonus for the finishing place.</summary>
        public int PlaceCoins;

        /// <summary>Bonus from the score.</summary>
        public int ScoreCoins;

        /// <summary>Cup trophy bonus (last round of a cup only).</summary>
        public int TrophyCoins;

        public bool StarFinish;
        public bool StarAllStars;
        public bool StarTopTwo;

        /// <summary>Experience for the pet that raced.</summary>
        public int Xp;

        public int TotalCoins => CollectedCoins + PlaceCoins + ScoreCoins + TrophyCoins;

        public int Stars => (StarFinish ? 1 : 0) + (StarAllStars ? 1 : 0) + (StarTopTwo ? 1 : 0);
    }

    /// <summary>
    /// How much a race is worth (P12). Coins = what was collected + a place bonus + a score
    /// bonus; up to 3 stars (finish, every star on the track collected, top 2); pet XP. Cups
    /// add the trophy bonus. Data only - <see cref="Calculate"/> is a pure function.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Reward Table", fileName = "RewardTable")]
    public sealed class RewardTable : ScriptableObject
    {
        [Tooltip("Bonus coins by finishing place (1st, 2nd, 3rd, 4th). Unfinished races get the last entry.")]
        [SerializeField]
        private int[] placeCoins = { 25, 18, 12, 8 };

        [Tooltip("One bonus coin for every this many score points.")]
        [SerializeField]
        [Min(1)]
        private int scorePerBonusCoin = 250;

        [Tooltip("Most bonus coins the score can give in one race.")]
        [SerializeField]
        [Min(0)]
        private int maxScoreCoins = 40;

        [Tooltip("Cup trophy bonus coins: Ribbon, Bronze, Silver, Gold.")]
        [SerializeField]
        private int[] trophyCoins = { 10, 20, 30, 50 };

        [Header("Pet XP")]
        [Tooltip("XP for finishing a race (or for any Endless run).")]
        [SerializeField]
        [Min(0)]
        private int xpFinish = 20;

        [Tooltip("Extra XP by finishing place (1st, 2nd, 3rd, 4th).")]
        [SerializeField]
        private int[] xpPlace = { 20, 15, 10, 5 };

        [Tooltip("Endless: XP per 100 m run.")]
        [SerializeField]
        [Min(0)]
        private int xpPer100MetresEndless = 4;

        [Tooltip("Most XP one race can give.")]
        [SerializeField]
        [Min(1)]
        private int maxXpPerRace = 80;

        public int TrophyCoins(TrophyTier tier)
        {
            int index = Mathf.Clamp((int)tier, 0, trophyCoins.Length - 1);
            return trophyCoins.Length > 0 ? Mathf.Max(0, trophyCoins[index]) : 0;
        }

        /// <summary>The reward for one race, from its results alone (deterministic).</summary>
        public RaceReward Calculate(RaceResults results)
        {
            var reward = new RaceReward();
            if (results == null)
            {
                return reward;
            }

            RacerResult player = results.PlayerResult;
            reward.CollectedCoins = Mathf.Max(0, results.PawCoins);
            reward.ScoreCoins = Mathf.Min(maxScoreCoins, Mathf.Max(0, player.Stats.Score) / Mathf.Max(1, scorePerBonusCoin));

            if (results.IsEndless)
            {
                // Endless has no places: score bonus and XP by distance only, no stars.
                reward.Xp = Mathf.Min(maxXpPerRace, xpFinish + Mathf.FloorToInt(player.DistanceTravelled / 100f) * xpPer100MetresEndless);
                return reward;
            }

            int place = Mathf.Max(1, player.Position);
            reward.PlaceCoins = player.Finished ? Pick(placeCoins, place) : Pick(placeCoins, placeCoins.Length);
            reward.StarFinish = player.Finished;
            reward.StarAllStars = player.Finished && results.TotalStars > 0 && results.Stars >= results.TotalStars;
            reward.StarTopTwo = player.Finished && place <= 2;
            reward.Xp = Mathf.Min(maxXpPerRace, (player.Finished ? xpFinish : xpFinish / 2) + (player.Finished ? Pick(xpPlace, place) : 0));
            return reward;
        }

        private static int Pick(int[] table, int place)
        {
            if (table == null || table.Length == 0)
            {
                return 0;
            }

            return Mathf.Max(0, table[Mathf.Clamp(place - 1, 0, table.Length - 1)]);
        }
    }
}
