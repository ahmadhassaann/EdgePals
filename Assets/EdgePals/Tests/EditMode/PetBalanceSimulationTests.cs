using System.Collections.Generic;
using System.Text;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.PowerUps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P04 balance check: four equal-skill bots, one per pet, race the real Sunny Meadow many
    /// times; each pet must win between 20 and 30 percent.
    ///
    /// A model, in the spirit of the Module 4 balance work - not the game loop - built from the
    /// project's real data: the track plan and its validated obstacle rows, the TrackConfig
    /// speed curve and top-speed cap, the Normal AI profile's mistake rate and stumble, and each
    /// pet's stats through PetStats.Clamped. What the model assumes:
    ///
    ///   race time  = the speed curve integrated over the track at the pet's pace (capped at
    ///                MaxForwardSpeed) + the launch from GO, which better acceleration shortens;
    ///   a mistake  = a stumble costing 0.225 x recovery seconds (speed ramps 0.6 -> 1);
    ///   mistake rate per row = the Normal profile's 20%, never in the grace rows, never twice
    ///                running, scaled by the pet's relevant strength: dodge-only rows (crates,
    ///                rolling toys) by (lane change multiplier)^2, in-lane rows (every lane needs a
    ///                jump or slide) by 1 / input buffer, and choice rows (a clear lane or an
    ///                in-lane action) by whichever of the two suits the pet better.
    /// </summary>
    public sealed class PetBalanceSimulationTests
    {
        private const string CatalogPath = "Assets/EdgePals/Data/Pets/PetCatalog.asset";
        private const string TrackConfigPath = "Assets/EdgePals/Data/Tracks/TrackConfig.asset";
        private const string TrackPath = "Assets/EdgePals/Data/Tracks/Track01_SunnyMeadow.asset";
        private const string LibraryPath = "Assets/EdgePals/Data/Tracks/TrackSegmentLibrary.asset";
        private const string NormalProfilePath = "Assets/EdgePals/Data/Race/AI_Normal.asset";
        private const int Races = 10000;

        private const string PowerUpCatalogPath = "Assets/EdgePals/Data/PowerUps/PowerUpCatalog.asset";

        private enum RowKind
        {
            DodgeOnly,
            InLaneOnly,
            Choice
        }

        private struct Row
        {
            public RowKind Kind;

            /// <summary>At most one safe lane. Reported only, as a track statistic.</summary>
            public bool Hard;
        }

        [Test]
        public void EveryPetStatIsInsideTheFairEnvelope()
        {
            foreach (PetDefinition pet in LoadCatalog().Pets)
            {
                PetStats raw = pet.Stats;
                PetStats clamped = raw.Clamped(pet.DisplayName);
                Assert.AreEqual(raw.speedMultiplier, clamped.speedMultiplier, 1e-5f, pet.DisplayName + " speed");
                Assert.AreEqual(raw.laneChangeDuration, clamped.laneChangeDuration, 1e-5f, pet.DisplayName + " lane change");
                Assert.AreEqual(raw.slideDuration, clamped.slideDuration, 1e-5f, pet.DisplayName + " slide");
                Assert.AreEqual(raw.jumpHeight, clamped.jumpHeight, 1e-5f, pet.DisplayName + " jump height");
                Assert.AreEqual(raw.stumbleRecovery, clamped.stumbleRecovery, 1e-5f, pet.DisplayName + " recovery");
                Assert.AreEqual(raw.inputBuffer, clamped.inputBuffer, 1e-5f, pet.DisplayName + " buffer");
                Assert.AreEqual(raw.acceleration, clamped.acceleration, 1e-5f, pet.DisplayName + " acceleration");
            }
        }

        [Test]
        public void EachPetWinsBetweenTwentyAndThirtyPercent()
        {
            Simulate(false);
        }

        /// <summary>
        /// P05: the same races with signature moves. Each pet charges its move from coins (60% of
        /// the track's coins, spread evenly over the rows) and fires it as AiRunnerInput does, past
        /// the Normal profile's signature-skill roll: Happy Bark, Cat Dash and Super Hop rescue a
        /// row the pet was about to fumble (Super Hop cannot save a slide); Mini Zoomies fires at
        /// the next row once charged, gaining the boost's time and making that row stumble-free.
        /// Coin bursts do not change race time.
        /// Signature rolls use their own random stream, so the mistakes match the test above.
        /// </summary>
        [Test]
        public void EachPetWinsBetweenTwentyAndThirtyPercentWithSignatures()
        {
            Simulate(true);
        }

        private static void Simulate(bool withSignatures)
        {
            PetCatalog catalog = LoadCatalog();
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(TrackConfigPath);
            var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(TrackPath);
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(LibraryPath);
            var normal = AssetDatabase.LoadAssetAtPath<AiProfile>(NormalProfilePath);
            Assert.IsNotNull(config);
            Assert.IsNotNull(track);
            Assert.IsNotNull(library);
            Assert.IsNotNull(normal);

            TrackPlan plan = TrackPlan.Build(track, library);
            plan.BuildRows(config);
            List<Row> rows = ClassifyRows(plan.Rows);
            Assert.Greater(rows.Count, 10, "The track should have obstacle rows.");

            int petCount = catalog.Pets.Count;
            var stats = new PetStats[petCount];
            var baseTimes = new double[petCount];
            for (int p = 0; p < petCount; p++)
            {
                stats[p] = catalog.Pets[p].Stats.Clamped(catalog.Pets[p].DisplayName);
                baseTimes[p] = RaceTime(config, plan.FinishDistance, stats[p].speedMultiplier * normal.SpeedMultiplier) +
                               0.35 / stats[p].acceleration * (1 - 0.45) / 2;
            }

            // Signatures (P05).
            var moves = new SignatureMoveDefinition[petCount];
            double coinsPerRow = 0;
            double zoomies = 1.18;
            if (withSignatures)
            {
                var powerUps = AssetDatabase.LoadAssetAtPath<PowerUpCatalog>(PowerUpCatalogPath);
                Assert.IsNotNull(powerUps, "Build the power-up content first (Tools > EdgePals > Power-Ups).");
                for (int p = 0; p < petCount; p++)
                {
                    moves[p] = powerUps.FindSignature(catalog.Pets[p].SignatureMoveId);
                    Assert.IsNotNull(moves[p], catalog.Pets[p].DisplayName + " has no signature move in the catalog.");
                }

                PowerUpDefinition zoomiesDefinition = powerUps.FindPowerUp(PowerUpEffect.Zoomies);
                zoomies = zoomiesDefinition != null ? zoomiesDefinition.Magnitude : zoomies;
                coinsPerRow = CoinsOnTrack(plan) * 0.6 / rows.Count;
            }

            var wins = new int[petCount];
            var random = new System.Random(20261006);
            var signatureRandom = new System.Random(5167);
            var order = new List<Row>(rows);
            var times = new double[petCount];
            var uses = new int[petCount];

            for (int race = 0; race < Races; race++)
            {
                Shuffle(order, random);
                for (int p = 0; p < petCount; p++)
                {
                    double t = baseTimes[p];
                    bool previousMistake = false;
                    double charge = 0;
                    for (int i = 0; i < order.Count; i++)
                    {
                        bool immune = false;
                        bool speedMove = withSignatures && moves[p].Effect == SignatureEffect.MiniZoomies;
                        if (withSignatures)
                        {
                            charge += coinsPerRow;

                            // Mini Zoomies fires at the next row once charged.
                            if (speedMove && charge >= moves[p].ChargeCoins && signatureRandom.NextDouble() < normal.SignatureSkill)
                            {
                                charge = 0;
                                uses[p]++;
                                immune = true;

                                // Boost seconds at the Zoomies multiplier, then a one-second ease back.
                                t -= moves[p].Magnitude * (zoomies - 1) + (zoomies - 1) / 2;
                            }
                        }

                        if (i < normal.GraceRows || previousMistake)
                        {
                            previousMistake = false;
                            continue;
                        }

                        double dodge = stats[p].laneChangeDuration * stats[p].laneChangeDuration;
                        double inLane = 1.0 / stats[p].inputBuffer;
                        double scale = order[i].Kind == RowKind.DodgeOnly ? dodge
                            : order[i].Kind == RowKind.InLaneOnly ? inLane
                            : System.Math.Min(dodge, inLane);
                        double chance = normal.MistakeChance * scale;

                        previousMistake = random.NextDouble() < chance;
                        if (previousMistake && immune)
                        {
                            previousMistake = false;
                        }
                        else if (previousMistake && withSignatures && !speedMove && charge >= moves[p].ChargeCoins &&
                                 (moves[p].Effect != SignatureEffect.SuperHop || order[i].Kind != RowKind.InLaneOnly) &&
                                 signatureRandom.NextDouble() < normal.SignatureSkill)
                        {
                            // A rescue: Happy Bark's shield, Cat Dash's immunity or Super Hop's spring
                            // jump turns the fumble into a clean pass. (Super Hop cannot save a slide.)
                            charge = 0;
                            uses[p]++;
                            previousMistake = false;
                        }

                        if (previousMistake)
                        {
                            t += 0.225 * normal.StumbleRecoverySeconds * stats[p].stumbleRecovery;
                        }
                    }

                    times[p] = t;
                }

                int winner = 0;
                for (int p = 1; p < petCount; p++)
                {
                    if (times[p] < times[winner])
                    {
                        winner = p;
                    }
                }

                wins[winner]++;
            }

            int dodges = rows.FindAll(k => k.Kind == RowKind.DodgeOnly).Count;
            int inLaneRows = rows.FindAll(k => k.Kind == RowKind.InLaneOnly).Count;
            int hard = rows.FindAll(k => k.Hard).Count;
            var report = new StringBuilder("[EdgePals balance" + (withSignatures ? " + signatures" : string.Empty) + "] " + Races +
                                           " races, " + rows.Count + " obstacle rows (" + dodges + " dodge-only, " + inLaneRows +
                                           " in-lane-only, " + (rows.Count - dodges - inLaneRows) + " choice; " + hard + " hard):");
            if (withSignatures)
            {
                report.Append(" coins/row ").Append(coinsPerRow.ToString("0.00")).Append(';');
            }

            for (int p = 0; p < petCount; p++)
            {
                report.Append("  ").Append(catalog.Pets[p].DisplayName).Append(' ')
                      .Append((100.0 * wins[p] / Races).ToString("0.0")).Append('%')
                      .Append(" (base ").Append(baseTimes[p].ToString("0.00")).Append('s');
                if (withSignatures)
                {
                    report.Append(", ").Append((uses[p] / (double)Races).ToString("0.00")).Append(" moves/race");
                }

                report.Append(')');
            }

            Debug.Log(report.ToString());

            for (int p = 0; p < petCount; p++)
            {
                double share = 100.0 * wins[p] / Races;
                Assert.That(share, Is.InRange(20.0, 30.0), catalog.Pets[p].DisplayName + " wins " + share.ToString("0.0") + "%");
            }
        }

        private static int CoinsOnTrack(TrackPlan plan)
        {
            int coins = 0;
            for (int s = 0; s < plan.Segments.Count; s++)
            {
                TrackSegmentAuthoring authoring = plan.Segments[s].Authoring;
                if (authoring == null)
                {
                    continue;
                }

                IReadOnlyList<CollectiblePlacement> placements = authoring.Collectibles;
                for (int c = 0; c < placements.Count; c++)
                {
                    if (placements[c].definition != null)
                    {
                        coins += placements[c].definition.CoinValue * System.Math.Max(1, placements[c].count);
                    }
                }
            }

            return coins;
        }

        private static PetCatalog LoadCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PetCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, "Build the pets first (Tools > EdgePals > Pets > Build Pet Prefabs).");
            Assert.AreEqual(4, catalog.Pets.Count);
            return catalog;
        }

        /// <summary>What a pet has to do at each row, judged from the validated lane actions.</summary>
        private static List<Row> ClassifyRows(IReadOnlyList<ObstacleRow> rows)
        {
            var kinds = new List<Row>(rows.Count);
            foreach (ObstacleRow row in rows)
            {
                int jump = 0;
                int slide = 0;
                int clear = 0;
                for (int lane = 0; lane < row.LaneActions.Length; lane++)
                {
                    switch (row.GetAction(lane))
                    {
                        case EvasionAction.None: clear++; break;
                        case EvasionAction.Jump: jump++; break;
                        case EvasionAction.Slide: slide++; break;
                    }
                }

                int safe = 0;
                for (int lane = 0; lane < row.LaneActions.Length; lane++)
                {
                    if (row.IsLaneSafe(lane))
                    {
                        safe++;
                    }
                }

                bool canAct = jump + slide > 0;
                RowKind kind = !canAct ? RowKind.DodgeOnly : clear == 0 ? RowKind.InLaneOnly : RowKind.Choice;
                kinds.Add(new Row { Kind = kind, Hard = safe <= 1 });
            }

            return kinds;
        }

        private static double RaceTime(TrackConfig config, float finishDistance, float paceMultiplier)
        {
            double time = 0;
            for (float d = 0f; d < finishDistance; d += 1f)
            {
                double speed = Mathf.Min(config.GetSpeedAtProgress(d / finishDistance) * paceMultiplier, config.MaxForwardSpeed);
                time += 1.0 / speed;
            }

            return time;
        }

        private static void Shuffle(List<Row> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                Row swap = list[i];
                list[i] = list[j];
                list[j] = swap;
            }
        }
    }
}
