using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Race;

namespace EdgePals.Session
{
    /// <summary>How tracks are seeded within a session.</summary>
    public enum SeedPolicy
    {
        /// <summary>Each track's own fixed seed: a track is the same every time (learnable, reproducible).</summary>
        FixedPerTrack = 0,

        /// <summary>A new seed per run (Endless).</summary>
        PerRun = 1
    }

    /// <summary>
    /// One play session: a cup of three rounds, a single race, or an Endless run. Plain data,
    /// unit-tested, held by the <see cref="SessionService"/> so it survives scene loads.
    /// </summary>
    public sealed class RaceSession
    {
        /// <summary>Coins awarded for each trophy tier, on top of the coins collected in the races.</summary>
        public static readonly int[] TrophyCoinBonus = { 10, 20, 30, 50 };

        private readonly List<RaceResults> _rounds = new List<RaceResults>(3);

        public GameModeType Mode { get; private set; }
        public CupDefinition Cup { get; private set; }
        public int RoundIndex { get; private set; }
        public TrackDefinition SingleTrack { get; private set; }
        public TrackDefinition EndlessTrack { get; private set; }
        public string PlayerPetId { get; set; } = string.Empty;
        public string[] RivalPetIds { get; set; } = new string[0];
        public AiSkillTier Difficulty { get; set; } = AiSkillTier.Normal;
        public SeedPolicy Seeds { get; private set; }
        public int RunSeed { get; private set; }
        public CupStandings Standings { get; } = new CupStandings();
        public IReadOnlyList<RaceResults> RoundResults => _rounds;

        /// <summary>True once every round has been recorded.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>P11: the online room's lineup for this race, or null offline.</summary>
        public OnlineLineup Online { get; set; }

        public bool IsOnline => Online != null;

        /// <summary>P15: Puppy School, the tutorial (a single race with no rivals and no rewards).</summary>
        public bool IsTutorial { get; private set; }

        /// <summary>P15: the child's first real race (Easy bots, extra-generous catch-up). Set by the binder.</summary>
        public bool IsFirstRealRace { get; set; }

        public static RaceSession ForTutorial(TrackDefinition track, string petId)
        {
            return new RaceSession
            {
                Mode = GameModeType.SingleRace, SingleTrack = track, PlayerPetId = petId ?? string.Empty,
                Difficulty = AiSkillTier.Easy, IsTutorial = true
            };
        }

        public static RaceSession ForCup(CupDefinition cup, string petId, AiSkillTier difficulty)
        {
            return new RaceSession { Mode = GameModeType.Cup, Cup = cup, PlayerPetId = petId ?? string.Empty, Difficulty = difficulty };
        }

        public static RaceSession ForSingleRace(TrackDefinition track, string petId, AiSkillTier difficulty)
        {
            return new RaceSession { Mode = GameModeType.SingleRace, SingleTrack = track, PlayerPetId = petId ?? string.Empty, Difficulty = difficulty };
        }

        public static RaceSession ForEndless(TrackDefinition endless, string petId, int runSeed)
        {
            return new RaceSession
            {
                Mode = GameModeType.Endless, EndlessTrack = endless, PlayerPetId = petId ?? string.Empty,
                Seeds = SeedPolicy.PerRun, RunSeed = runSeed
            };
        }

        public int RoundCount => Mode == GameModeType.Cup && Cup != null ? Cup.RoundCount : 1;
        public bool IsLastRound => RoundIndex >= RoundCount - 1;

        /// <summary>The track for the round about to be raced.</summary>
        public TrackDefinition CurrentTrack
        {
            get
            {
                switch (Mode)
                {
                    case GameModeType.Cup:
                        return Cup != null && RoundIndex < Cup.RoundCount ? Cup.Rounds[RoundIndex] : null;
                    case GameModeType.Endless:
                        return EndlessTrack;
                    default:
                        return SingleTrack;
                }
            }
        }

        /// <summary>
        /// Records a finished race: works out each racer's round points (cup table, or the
        /// default table for a single race; Endless has none), writes them into the results and
        /// adds them to the standings. Returns the points per placing, in placing order.
        /// </summary>
        public int[] RecordRound(RaceResults results)
        {
            if (results == null || IsComplete)
            {
                return new int[0];
            }

            _rounds.Add(results);
            IReadOnlyList<RacerResult> placings = results.Placings;
            var earned = new int[placings.Count];
            if (Mode != GameModeType.Endless)
            {
                int[] table = Cup != null ? Cup.PointsTableCopy() : PointsTable.Default;
                int starBonus = Cup != null ? Cup.AllStarsBonus : 0;
                var ids = new List<int>(placings.Count);
                var places = new List<int>(placings.Count);
                var names = new List<string>(placings.Count);
                var players = new List<bool>(placings.Count);
                var bonus = new List<int>(placings.Count);
                for (int i = 0; i < placings.Count; i++)
                {
                    RacerResult r = placings[i];
                    ids.Add(r.RacerId >= 0 ? r.RacerId : i);
                    places.Add(r.Position);
                    names.Add(r.DisplayName);
                    players.Add(r.IsPlayer);
                    bool allStars = results.TotalStars > 0 && r.Stats.Stars >= results.TotalStars;
                    bonus.Add(allStars ? starBonus : 0);
                }

                earned = Standings.AddRound(ids, places, names, players, table, bonus);
                for (int i = 0; i < placings.Count; i++)
                {
                    results.SetRoundPoints(ids[i], earned[i]);
                }
            }

            if (IsLastRound)
            {
                IsComplete = true;
            }

            return earned;
        }

        /// <summary>Moves on to the next round. False when the session is over.</summary>
        public bool AdvanceRound()
        {
            if (IsComplete || IsLastRound)
            {
                IsComplete = true;
                return false;
            }

            RoundIndex++;
            return true;
        }

        /// <summary>The player's overall cup place (1 = winner).</summary>
        public int PlayerCupPlace
        {
            get
            {
                IReadOnlyList<CupEntry> ranked = Standings.Ranked;
                for (int i = 0; i < ranked.Count; i++)
                {
                    if (ranked[i].IsPlayer)
                    {
                        return i + 1;
                    }
                }

                return ranked.Count + 1;
            }
        }

        public TrophyTier PlayerTrophy => Cup != null ? Cup.TrophyFor(PlayerCupPlace) : TrophyTier.Ribbon;

        /// <summary>Coins the player takes home: everything collected, plus the trophy bonus for a cup.</summary>
        public int RewardCoins
        {
            get
            {
                int coins = 0;
                for (int i = 0; i < _rounds.Count; i++)
                {
                    coins += _rounds[i].PlayerResult.Stats.Coins;
                }

                if (Mode == GameModeType.Cup && IsComplete)
                {
                    coins += TrophyCoinBonus[(int)PlayerTrophy];
                }

                return coins;
            }
        }
    }
}
