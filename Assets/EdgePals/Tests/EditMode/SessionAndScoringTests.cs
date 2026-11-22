using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Scoring;
using EdgePals.Session;
using NUnit.Framework;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P08: Grand Prix points, tie-breaks, trophies and the session flow (CupStandings,
    /// RaceSession), and every scoring rule (ScoreTracker), all as plain data.
    /// </summary>
    public sealed class SessionAndScoringTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created)
            {
                Object.DestroyImmediate(o);
            }

            _created.Clear();
        }

        // -----------------------------------------------------------------
        // Points, tie-breaks, trophies
        // -----------------------------------------------------------------

        [Test]
        public void PointsTableIsTenSevenFiveThree()
        {
            Assert.AreEqual(10, PointsTable.For(PointsTable.Default, 1));
            Assert.AreEqual(7, PointsTable.For(PointsTable.Default, 2));
            Assert.AreEqual(5, PointsTable.For(PointsTable.Default, 3));
            Assert.AreEqual(3, PointsTable.For(PointsTable.Default, 4));
            Assert.AreEqual(0, PointsTable.For(PointsTable.Default, 5));
        }

        [Test]
        public void StandingsAccumulateAcrossRounds()
        {
            var standings = new CupStandings();
            AddRound(standings, 1, 2, 3, 4);
            AddRound(standings, 2, 1, 4, 3);
            AddRound(standings, 1, 3, 2, 4);

            Assert.AreEqual(10 + 7 + 10, standings.Find(0).Points);
            Assert.AreEqual(7 + 10 + 5, standings.Find(1).Points);
            Assert.AreEqual(5 + 3 + 7, standings.Find(2).Points);
            Assert.AreEqual(3 + 5 + 3, standings.Find(3).Points);
            Assert.AreEqual(1, standings.PlaceOf(0));
            Assert.AreEqual(2, standings.PlaceOf(1));
            Assert.AreEqual(3, standings.RoundsPlayed);
        }

        [Test]
        public void TiesGoToTheBetterLastRoundFinish()
        {
            var standings = new CupStandings();

            // Racer 0: 10 + 3 = 13. Racer 1: 3 + 10 = 13. Racer 1 won the last round.
            AddRound(standings, 1, 4, 2, 3);
            AddRound(standings, 4, 1, 3, 2);
            Assert.AreEqual(standings.Find(0).Points, standings.Find(1).Points);
            Assert.AreEqual(1, standings.PlaceOf(1), "The better last-round finish breaks the tie.");
            Assert.AreEqual(2, standings.PlaceOf(0));
        }

        [Test]
        public void TrophiesByOverallPlaceEveryoneGetsSomething()
        {
            CupDefinition cup = NewCup();
            Assert.AreEqual(TrophyTier.Gold, cup.TrophyFor(1));
            Assert.AreEqual(TrophyTier.Silver, cup.TrophyFor(2));
            Assert.AreEqual(TrophyTier.Bronze, cup.TrophyFor(3));
            Assert.AreEqual(TrophyTier.Ribbon, cup.TrophyFor(4));
        }

        [Test]
        public void CupSessionPlaysThreeRoundsThenCompletes()
        {
            CupDefinition cup = NewCup();
            var session = RaceSession.ForCup(cup, "biscuit", AiSkillTier.Normal);
            Assert.AreEqual(3, session.RoundCount);
            Assert.AreSame(cup.Rounds[0], session.CurrentTrack);

            // The player wins round 1, is 2nd in round 2, wins round 3: 10 + 7 + 10 = 27, Gold.
            int[] playerPlaces = { 1, 2, 1 };
            for (int round = 0; round < 3; round++)
            {
                RaceResults results = Results(playerPlaces[round], coins: 12, stars: 0, totalStars: 3);
                int[] earned = session.RecordRound(results);
                Assert.AreEqual(4, earned.Length);
                Assert.AreEqual(PointsTable.For(PointsTable.Default, playerPlaces[round]), results.PlayerResult.RoundPoints);
                bool more = session.AdvanceRound();
                Assert.AreEqual(round < 2, more);
                if (more)
                {
                    Assert.AreSame(cup.Rounds[round + 1], session.CurrentTrack);
                }
            }

            Assert.IsTrue(session.IsComplete);
            Assert.AreEqual(27, session.Standings.Find(0).Points);
            Assert.AreEqual(TrophyTier.Gold, session.PlayerTrophy);
            Assert.AreEqual(3 * 12 + RaceSession.TrophyCoinBonus[(int)TrophyTier.Gold], session.RewardCoins);
        }

        [Test]
        public void CollectingEveryStarEarnsTheBonusPoint()
        {
            var session = RaceSession.ForCup(NewCup(), null, AiSkillTier.Normal);
            RaceResults results = Results(2, coins: 0, stars: 3, totalStars: 3);
            session.RecordRound(results);
            Assert.AreEqual(7 + 1, results.PlayerResult.RoundPoints);
        }

        [Test]
        public void SingleRaceIsOneRoundAndEndless()
        {
            var single = RaceSession.ForSingleRace(Track("single"), null, AiSkillTier.Easy);
            Assert.AreEqual(1, single.RoundCount);
            single.RecordRound(Results(1, 5, 0, 0));
            Assert.IsTrue(single.IsComplete);
            Assert.IsFalse(single.AdvanceRound());

            var endless = RaceSession.ForEndless(Track("endless"), null, 99);
            Assert.AreEqual(SeedPolicy.PerRun, endless.Seeds);
            Assert.AreEqual(99, endless.RunSeed);
        }

        // -----------------------------------------------------------------
        // Scoring
        // -----------------------------------------------------------------

        [Test]
        public void DistanceCoinsStarsAndPowerUps()
        {
            ScoreTracker t = Tracker();
            t.SetDistance(123.9f);
            Assert.AreEqual(123, t.Score);
            t.Process(E(RaceEventType.CoinCollected, a: 2));
            Assert.AreEqual(123 + 20, t.Score);
            t.Process(E(RaceEventType.StarCollected, a: 1));
            Assert.AreEqual(123 + 20 + 100, t.Score);
            t.Process(E(RaceEventType.PowerUpCollected));
            Assert.AreEqual(123 + 20 + 100 + 25, t.Score);
            Assert.AreEqual(2, t.Coins);
            Assert.AreEqual(1, t.Stars);
            Assert.AreEqual(1, t.PowerUpsUsed);
        }

        [Test]
        public void ComboStepsReachX2AtThreeAndX5AtTwenty()
        {
            ScoreTracker t = Tracker();
            int[] expected = { 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5 };
            for (int i = 0; i < expected.Length; i++)
            {
                t.Process(Cleared(EvasionAction.ChangeLane, i, 10f * (i + 1)));
                Assert.AreEqual(expected[i], t.ComboMultiplier, "after " + (i + 1) + " clean passes");
            }

            Assert.AreEqual(5, t.BestCombo);
        }

        [Test]
        public void CleanPassesAreWorthTwentyTimesTheComboTheyReach()
        {
            ScoreTracker t = Tracker();
            t.Process(Cleared(EvasionAction.None, 0, 10f));
            t.Process(Cleared(EvasionAction.None, 1, 20f));
            t.Process(Cleared(EvasionAction.None, 2, 30f));

            // x1, x1, then x2 on the third.
            Assert.AreEqual(20 + 20 + 40, t.Score);
            Assert.AreEqual(3, t.CleanPasses);
        }

        [Test]
        public void ComboMultipliesCoinsAndAStumbleResetsIt()
        {
            ScoreTracker t = Tracker();
            for (int i = 0; i < 3; i++)
            {
                t.Process(Cleared(EvasionAction.None, i, 10f * (i + 1)));
            }

            int before = t.Score;
            t.Process(E(RaceEventType.CoinCollected, a: 1));
            Assert.AreEqual(before + 20, t.Score, "a coin at x2 is worth 20");

            t.Process(E(RaceEventType.ObstacleHit));
            Assert.AreEqual(1, t.ComboMultiplier);
            Assert.AreEqual(0, t.ComboSteps);
            before = t.Score;
            t.Process(E(RaceEventType.CoinCollected, a: 1));
            Assert.AreEqual(before + 10, t.Score, "back to x1 after a stumble");
            Assert.AreEqual(2, t.BestCombo, "the best combo is remembered");
        }

        [Test]
        public void PerfectJumpIsALateButCleanJump()
        {
            // Jump window 0.8 s, perfect within the last 25% = 0.2 s. Speed 10 m/s.
            ScoreTracker late = Tracker();
            late.Process(E(RaceEventType.Jumped, distance: 98.5f, speed: 10f));
            late.Process(Cleared(EvasionAction.Jump, 0, 100f));
            Assert.AreEqual(1, late.PerfectActions);
            Assert.AreEqual(20 + 40, late.Score, "clean +20 (x1), then perfect +40 (x1)");

            ScoreTracker early = Tracker();
            early.Process(E(RaceEventType.Jumped, distance: 95f, speed: 10f));
            early.Process(Cleared(EvasionAction.Jump, 0, 100f));
            Assert.AreEqual(0, early.PerfectActions, "0.5 s before the row is not in the last quarter");

            ScoreTracker slide = Tracker();
            slide.Process(E(RaceEventType.Slid, distance: 99f, speed: 10f));
            slide.Process(Cleared(EvasionAction.Slide, 0, 100f));
            Assert.AreEqual(1, slide.PerfectActions);
        }

        [Test]
        public void NearMissIsALateDodgeOutOfABlockedLane()
        {
            // Row 0 at 100 m: lane 1 blocked by a crate, lanes 0 and 2 clear.
            var row = new ObstacleRow(3) { Distance = 100f };
            row.LaneActions[1] = EvasionAction.ChangeLane;
            var rows = new List<ObstacleRow> { row };

            ScoreTracker t = Tracker(rows);
            t.Process(E(RaceEventType.LaneChanged, distance: 97.5f, speed: 10f, a: 0, b: 1));
            t.Process(Cleared(EvasionAction.None, 0, 100f));
            Assert.AreEqual(1, t.NearMisses);
            Assert.AreEqual(20 + 30, t.Score);

            ScoreTracker calm = Tracker(rows);
            calm.Process(E(RaceEventType.LaneChanged, distance: 90f, speed: 10f, a: 0, b: 1));
            calm.Process(Cleared(EvasionAction.None, 0, 100f));
            Assert.AreEqual(0, calm.NearMisses, "a dodge a whole second early is just good driving");
        }

        [Test]
        public void OtherRacersEventsAreIgnoredAndBonusScalesAwards()
        {
            ScoreTracker t = Tracker();
            t.Process(new RaceEventData(RaceEventType.CoinCollected, 2, 0f, 0f, 0, 0f, 5));
            Assert.AreEqual(0, t.Score);

            t.BonusMultiplier = 1.5f;
            t.Process(E(RaceEventType.StarCollected, a: 1));
            Assert.AreEqual(150, t.Score);
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private ScoreTracker Tracker(List<ObstacleRow> rows = null)
        {
            var config = ScriptableObject.CreateInstance<ScoreConfig>();
            _created.Add(config);
            var tracker = new ScoreTracker(0, config);
            tracker.Configure(rows, 0.8f, 0.8f);
            return tracker;
        }

        private static RaceEventData E(RaceEventType type, float distance = 0f, float speed = 10f, int a = 0, int b = 0)
        {
            return new RaceEventData(type, 0, 0f, distance, 1, speed, a, b);
        }

        private static RaceEventData Cleared(EvasionAction action, int rowIndex, float rowDistance)
        {
            return new RaceEventData(RaceEventType.ObstacleCleared, 0, 0f, rowDistance + 2f, 1, 10f, (int)action, rowIndex, rowDistance);
        }

        private static void AddRound(CupStandings standings, params int[] places)
        {
            var ids = new List<int> { 0, 1, 2, 3 };
            var names = new List<string> { "You", "Luna", "Clover", "Pepper" };
            var player = new List<bool> { true, false, false, false };
            standings.AddRound(ids, places, names, player, PointsTable.Default, null);
        }

        private TrackDefinition Track(string id)
        {
            var track = ScriptableObject.CreateInstance<TrackDefinition>();
            track.SetLegs(id, id, 1, new List<WorldLeg>());
            _created.Add(track);
            return track;
        }

        private CupDefinition NewCup()
        {
            var cup = ScriptableObject.CreateInstance<CupDefinition>();
            cup.EditorSetup("test_cup", "Test Cup", new List<TrackDefinition> { Track("r1"), Track("r2"), Track("r3") }, string.Empty);
            _created.Add(cup);
            return cup;
        }

        /// <summary>A four-racer result with the player (racer 0) in <paramref name="playerPlace"/>.</summary>
        private static RaceResults Results(int playerPlace, int coins, int stars, int totalStars)
        {
            var placings = new List<RacerResult>();
            int rival = 1;
            for (int place = 1; place <= 4; place++)
            {
                bool isPlayer = place == playerPlace;
                int id = isPlayer ? 0 : rival++;
                var stats = new RacerStats { Coins = isPlayer ? coins : 0, Stars = isPlayer ? stars : 0 };
                placings.Add(new RacerResult(isPlayer ? "You" : "Rival " + id, isPlayer, place, true, 60f + place, 860f, 0, id, stats, 0));
            }

            return new RaceResults("t", "Test", 65f, coins, stars, placings, totalStars, false);
        }
    }
}
