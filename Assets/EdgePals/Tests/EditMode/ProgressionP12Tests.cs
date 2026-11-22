using System;
using System.Collections.Generic;
using System.IO;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.PowerUps;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.Session;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P12 progression on the real generated data: rewards from the table (and persisted),
    /// unlock rules with celebrations, daily missions keyed by date with nothing lost for
    /// skipped days, the daily gift, the letter hunt carrying over, golden paws in fair spots
    /// on every track, stickers and album pages, pet levels, save migration and a corrupt save.
    /// </summary>
    public sealed class ProgressionP12Tests
    {
        private const string ConfigPath = "Assets/EdgePals/Data/Progression/ProgressionConfig.asset";
        private const string SessionsPath = "Assets/EdgePals/Data/Session/SessionCatalog.asset";
        private const string PetsPath = "Assets/EdgePals/Data/Pets/PetCatalog.asset";
        private const string TrackConfigPath = "Assets/EdgePals/Data/Tracks/TrackConfig.asset";
        private const string LibraryPath = "Assets/EdgePals/Data/Tracks/TrackSegmentLibrary.asset";
        private const string PowerUpsPath = "Assets/EdgePals/Data/PowerUps/PowerUpCatalog.asset";

        private ProgressionConfig _config;
        private SessionCatalog _sessions;

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Clear();
            ProgressClock.Override = new DateTime(2026, 11, 13);
            ProgressClock.OffsetDays = 0;
            _config = AssetDatabase.LoadAssetAtPath<ProgressionConfig>(ConfigPath);
            _sessions = AssetDatabase.LoadAssetAtPath<SessionCatalog>(SessionsPath);
            Assert.IsNotNull(_config, "Build the progression content first (Tools > EdgePals > Progression).");
            Assert.IsNotNull(_sessions);
            ServiceLocator.Register(_sessions);
        }

        [TearDown]
        public void TearDown()
        {
            ProgressClock.Override = null;
            ProgressClock.OffsetDays = 0;
            ServiceLocator.Clear();
        }

        private ProfileService Profile(ISaveService save = null)
        {
            var profile = new ProfileService(save, AssetDatabase.LoadAssetAtPath<PetCatalog>(PetsPath));
            profile.SetProgression(_config);
            profile.Initialize();
            return profile;
        }

        private static RaceResults Results(int place, bool finished, int coins, int stars, int totalStars, int score, string petId = "biscuit",
            bool endless = false, string trackId = "meadow_01", int powerUps = 0)
        {
            var placings = new List<RacerResult>();
            for (int p = 1; p <= 4; p++)
            {
                bool you = p == place;
                var stats = new RacerStats { Score = you ? score : 0, Coins = you ? coins : 0, Stars = you ? stars : 0, PowerUpsUsed = you ? powerUps : 0 };
                placings.Add(new RacerResult(you ? "You" : "Rival", you, p, !you || finished, 60f + p, 800f, 0, p - 1, stats, 0, you ? petId : "luna"));
            }

            return new RaceResults(trackId, "Test", 65f, coins, stars, placings, totalStars, endless);
        }

        // -----------------------------------------------------------------
        // 1. Rewards
        // -----------------------------------------------------------------

        [Test]
        public void Rewards_FollowTheTable_AndPersistThroughARealSaveFile()
        {
            string file = "edgepals_p12_" + Guid.NewGuid().ToString("N") + ".json";
            var save = new SaveService(file);
            save.Initialize();
            try
            {
                ProfileService profile = Profile(save);
                RaceResults results = Results(1, true, 40, 5, 5, 3000);
                RaceReward expected = _config.Rewards.Calculate(results);
                Assert.AreEqual(40, expected.CollectedCoins);
                Assert.Greater(expected.PlaceCoins, 0);
                Assert.AreEqual(Math.Min(40, 3000 / 250), expected.ScoreCoins);
                Assert.AreEqual(3, expected.Stars, "Finished, all stars collected, top 2.");
                Assert.Greater(expected.Xp, 0);

                RaceReward reward = profile.CompleteRace(results, RaceTally.Empty, null);
                Assert.AreEqual(expected.TotalCoins, reward.TotalCoins);
                int coinsAfter = profile.Data.pawCoins;
                Assert.GreaterOrEqual(coinsAfter, expected.TotalCoins, "Coins (plus any mission reward) are banked.");
                Assert.AreEqual(3, profile.Data.totalStars);
                Assert.AreEqual(expected.Xp, profile.PetXp("biscuit"));

                // Fourth, unfinished: no stars, the smallest place bonus.
                RaceReward last = _config.Rewards.Calculate(Results(4, false, 0, 0, 5, 0));
                Assert.AreEqual(0, last.Stars);

                // "Restart the app": a new save service reads the same file.
                var reloaded = new SaveService(file);
                reloaded.Initialize();
                Assert.AreEqual(coinsAfter, reloaded.Data.pawCoins);
                Assert.AreEqual(3, reloaded.Data.totalStars);
                Assert.AreEqual(1, reloaded.Data.racesFinished);
                Assert.AreEqual(expected.Xp, reloaded.Data.GetOrCreatePetProgress("biscuit").xp);
            }
            finally
            {
                File.Delete(Path.Combine(Application.persistentDataPath, file));
                File.Delete(Path.Combine(Application.persistentDataPath, file + ".bak"));
            }
        }

        [Test]
        public void CupTrophy_GivesTableBonusAndTrophySticker()
        {
            ProfileService profile = Profile();
            CupDefinition cup = _sessions.Cups[0];
            RaceSession session = RaceSession.ForCup(cup, "biscuit", AiSkillTier.Normal);
            for (int round = 0; round < cup.RoundCount; round++)
            {
                RaceResults results = Results(1, true, 10, 0, 5, 0);
                session.RecordRound(results);
                profile.CompleteRace(results, RaceTally.Empty, session);
                if (!session.IsComplete)
                {
                    session.AdvanceRound();
                }
            }

            Assert.IsTrue(session.IsComplete);
            Assert.AreEqual((int)TrophyTier.Gold, profile.BestTrophy(cup.CupId));
            Assert.AreEqual(_config.Rewards.TrophyCoins(TrophyTier.Gold), profile.LastReward.TrophyCoins);
            Assert.IsTrue(profile.HasSticker(ProfileService.TrophyStickerId(cup.CupId)));
        }

        // -----------------------------------------------------------------
        // 2. Unlocks
        // -----------------------------------------------------------------

        [Test]
        public void UnlockRules_OpenPetsAndCupsAtTheRightMoment_WithCelebrations()
        {
            ProfileService profile = Profile();
            PetCatalog pets = profile.Pets;
            Assert.IsTrue(profile.IsPetUnlocked(pets.Find("biscuit")), "Biscuit is free.");
            Assert.IsFalse(profile.IsPetUnlocked(pets.Find("luna")));
            Assert.IsFalse(profile.IsPetUnlocked(pets.Find("clover")));
            Assert.IsFalse(profile.IsCupUnlocked(_sessions.FindCup("splash_cup")));
            Assert.AreEqual(0, profile.PendingCelebrations);

            // Finishing the Sunny Cup: Luna and the Splash Cup open, each celebrated once.
            profile.RecordCup("sunny_cup", TrophyTier.Bronze, 0);
            Assert.IsTrue(profile.IsPetUnlocked(pets.Find("luna")));
            Assert.IsTrue(profile.IsCupUnlocked(_sessions.FindCup("splash_cup")));
            var kinds = new List<CelebrationKind>();
            while (profile.TryTakeCelebration(out Celebration c))
            {
                kinds.Add(c.Kind);
            }

            CollectionAssert.Contains(kinds, CelebrationKind.PetUnlocked);
            CollectionAssert.Contains(kinds, CelebrationKind.CupUnlocked);
            profile.Commit();
            Assert.AreEqual(0, profile.PendingCelebrations, "Nothing is celebrated twice.");

            // Clover at 15 stars, not 14.
            profile.Data.totalStars = 14;
            profile.Commit();
            Assert.IsFalse(profile.IsPetUnlocked(pets.Find("clover")));
            profile.Data.totalStars = 15;
            profile.Commit();
            Assert.IsTrue(profile.IsPetUnlocked(pets.Find("clover")));

            // Pepper after the Splash Cup.
            Assert.IsFalse(profile.IsPetUnlocked(pets.Find("pepper")));
            profile.RecordCup("splash_cup", TrophyTier.Ribbon, 0);
            Assert.IsTrue(profile.IsPetUnlocked(pets.Find("pepper")));
        }

        // -----------------------------------------------------------------
        // 3. Daily missions, gift, letters
        // -----------------------------------------------------------------

        [Test]
        public void DailyMissions_AreFixedPerDate_ChangeWithTheDate_AndSkippingLosesNothing()
        {
            ProfileService profile = Profile();
            var first = new List<string>(profile.EnsureTodaysMissions().missionIds);
            Assert.AreEqual(3, first.Count);
            var kinds = new HashSet<MissionKind>();
            for (int i = 0; i < 3; i++)
            {
                kinds.Add(profile.Mission(i, out _, out _).Kind);
            }

            Assert.AreEqual(3, kinds.Count, "Three different kinds a day.");
            CollectionAssert.AreEqual(first, new List<string>(Profile().EnsureTodaysMissions().missionIds), "Same date, same missions.");

            // Some progress and rewards today.
            profile.Data.pawLevel = 3;
            profile.Data.pawCoins = 500;
            profile.CompleteRace(Results(1, true, 30, 2, 5, 1000, powerUps: 3), new RaceTally { Jumps = 25, Slides = 20, Letter = -1 }, null);
            int coins = profile.Data.pawCoins;
            int stickers = profile.Data.stickerIds.Count;

            // Five days away: nothing is taken, the new day just has new missions.
            int differentDays = 0;
            for (int skip = 1; skip <= 5; skip++)
            {
                ProgressClock.OffsetDays = skip;
                var today = new List<string>(profile.EnsureTodaysMissions().missionIds);
                differentDays += string.Join(",", today) != string.Join(",", first) ? 1 : 0;
                for (int i = 0; i < 3; i++)
                {
                    profile.Mission(i, out int progress, out bool done);
                    Assert.AreEqual(0, progress, "A new day starts fresh.");
                    Assert.IsFalse(done);
                }
            }

            Assert.GreaterOrEqual(differentDays, 4, "Missions change with the date.");
            Assert.AreEqual(coins, profile.Data.pawCoins, "No coins lost for missing days.");
            Assert.AreEqual(stickers, profile.Data.stickerIds.Count, "No stickers lost.");
            Assert.AreEqual(3, profile.Data.pawLevel, "No Paw Level lost (no streaks).");
        }

        [Test]
        public void AllThreeMissions_RaisePawLevel_UpToDoubleScore()
        {
            ProfileService profile = Profile();
            MissionDay day = profile.EnsureTodaysMissions();
            day.missionIds.Clear();
            day.missionIds.AddRange(new[] { "jumps_20", "coins_50", "top2_1" });
            for (int i = 0; i < 3; i++)
            {
                day.progress[i] = 0;
                day.done[i] = false;
            }

            int coins = profile.Data.pawCoins;
            profile.CompleteRace(Results(1, true, 60, 0, 5, 0), new RaceTally { Jumps = 25, Letter = -1 }, null);
            for (int i = 0; i < 3; i++)
            {
                profile.Mission(i, out _, out bool done);
                Assert.IsTrue(done, day.missionIds[i]);
            }

            Assert.AreEqual(1, profile.PawLevel, "All three done: Paw Level up.");
            Assert.AreEqual(1f + _config.PawLevelStep, profile.ScoreMultiplier, 1e-4f);
            Assert.Greater(profile.Data.pawCoins - coins, profile.LastReward.TotalCoins, "Mission coins on top of the race reward.");

            // The same day again changes nothing; the multiplier never passes x2.
            profile.CompleteRace(Results(1, true, 60, 0, 5, 0), new RaceTally { Jumps = 25, Letter = -1 }, null);
            Assert.AreEqual(1, profile.PawLevel);
            profile.Data.pawLevel = 99;
            Assert.AreEqual(2f, profile.ScoreMultiplier, 1e-4f);
        }

        [Test]
        public void DailyGift_IsFixedByDate_OncePerDay()
        {
            ProfileService profile = Profile();
            DailyGift gift = profile.TodaysGift;
            Assert.IsNotNull(gift);
            Assert.AreSame(gift, Profile().TodaysGift, "Same date, same gift (shown, not random).");
            int before = profile.Data.pawCoins;
            Assert.IsTrue(profile.GiftAvailable);
            Assert.IsTrue(profile.OpenGift());
            Assert.Greater(profile.Data.pawCoins, before);
            Assert.IsFalse(profile.GiftAvailable);
            Assert.IsFalse(profile.OpenGift(), "Once a day.");
            ProgressClock.OffsetDays = 1;
            Assert.IsTrue(profile.GiftAvailable, "A new day, a new gift.");
        }

        [Test]
        public void LetterHunt_OnePerRace_CarriesOver_RewardsAFullSetOncePerWeek()
        {
            ProfileService profile = Profile();
            Assert.AreEqual(0, profile.NextLetterForRace(), "P first.");
            profile.CompleteRace(Results(2, true, 0, 0, 0, 0), new RaceTally { Letter = 0 }, null);
            profile.CompleteRace(Results(2, true, 0, 0, 0, 0), new RaceTally { Letter = 1 }, null);
            Assert.AreEqual(2, profile.NextLetterForRace(), "W next.");

            // Two weeks later the letters found are still there.
            ProgressClock.OffsetDays = 14;
            Assert.AreEqual(0b0011, profile.LettersFound);
            Assert.AreEqual(2, profile.NextLetterForRace());
            int coins = profile.Data.pawCoins;
            profile.CompleteRace(Results(2, true, 0, 0, 0, 0), new RaceTally { Letter = 2 }, null);
            profile.CompleteRace(Results(2, true, 0, 0, 0, 0), new RaceTally { Letter = 3 }, null);
            Assert.GreaterOrEqual(profile.Data.pawCoins - coins, _config.LetterHuntCoins);
            Assert.IsTrue(profile.HasSticker(_config.LetterHuntStickerId));
            Assert.AreEqual(-1, profile.NextLetterForRace(), "One set a week.");
            ProgressClock.OffsetDays = 21;
            Assert.AreEqual(0, profile.NextLetterForRace(), "Next week the hunt starts again.");
        }

        // -----------------------------------------------------------------
        // 4. Golden paws, stickers, album
        // -----------------------------------------------------------------

        [Test]
        public void GoldenPaws_TwoPerTrack_InFairSpots_OnEveryTrack()
        {
            var config = AssetDatabase.LoadAssetAtPath<TrackConfig>(TrackConfigPath);
            var library = AssetDatabase.LoadAssetAtPath<TrackSegmentLibrary>(LibraryPath);
            var powerUps = AssetDatabase.LoadAssetAtPath<PowerUpCatalog>(PowerUpsPath);
            int tracks = 0;
            foreach (TrackDefinition track in _sessions.Tracks.Tracks)
            {
                if (track == null || track.IsEndless)
                {
                    continue;
                }

                TrackPlan plan = TrackPlan.Build(track, library);
                plan.BuildRows(config);
                var bubbles = new List<PlannedPowerUp>();
                PowerUpPlanner.Build(plan, config, track, powerUps, bubbles);
                var specials = new List<PlannedSpecial>();
                SpecialPickupPlanner.Build(plan, config, track, bubbles, _config.GoldenPawsPerTrack, 2, specials);
                var issues = new List<ValidationIssue>();
                TrackValidator.ValidateSpecialPickups(plan.Rows, specials, bubbles, config, issues);
                Assert.IsTrue(TrackValidator.HasNoErrors(issues), track.TrackId + ": " + string.Join("; ", issues));
                int paws = specials.FindAll(s => s.Kind == SpecialPickupKind.GoldenPaw).Count;
                Assert.AreEqual(_config.GoldenPawsPerTrack, paws, track.TrackId + " should have its golden paws.");
                Assert.AreEqual(1, specials.FindAll(s => s.Kind == SpecialPickupKind.Letter).Count, track.TrackId + " letter");

                // Deterministic.
                var again = new List<PlannedSpecial>();
                SpecialPickupPlanner.Build(plan, config, track, bubbles, _config.GoldenPawsPerTrack, 2, again);
                Assert.AreEqual(specials.Count, again.Count);
                for (int i = 0; i < specials.Count; i++)
                {
                    Assert.AreEqual(specials[i].Distance, again[i].Distance);
                    Assert.AreEqual(specials[i].Lane, again[i].Lane);
                }

                // Every paw has its sticker in the album.
                for (int i = 0; i < paws; i++)
                {
                    Assert.IsNotNull(_config.Album.Find(StickerAlbum.PawStickerId(track.TrackId, i)), track.TrackId + " paw " + i);
                }

                tracks++;
            }

            Assert.Greater(tracks, 10);
        }

        [Test]
        public void GoldenPawsAndPages_GiveStickers_CompletePageGivesItsCosmeticOnce()
        {
            ProfileService profile = Profile();
            StickerPage page = _config.Album.FindPage("world.river");
            Assert.IsNotNull(page);
            foreach (StickerDefinition sticker in page.stickers)
            {
                Assert.IsFalse(profile.IsPageComplete(page.pageId));
                if (sticker.source == StickerSource.GoldenPaw)
                {
                    // paw.<trackId>.<index>
                    string rest = sticker.stickerId.Substring(4);
                    int dot = rest.LastIndexOf('.');
                    var tally = new RaceTally { TrackId = rest.Substring(0, dot), PawMask = 1 << int.Parse(rest.Substring(dot + 1)), Letter = -1 };
                    profile.BankPickupsOnly(tally);
                }
                else
                {
                    profile.AddSticker(sticker.stickerId);
                }

                Assert.IsTrue(profile.HasSticker(sticker.stickerId));
                Assert.IsTrue(profile.IsStickerNew(sticker.stickerId), "Waits for its placing animation.");
            }

            Assert.IsTrue(profile.IsPageComplete(page.pageId));
            CollectionAssert.Contains(profile.Data.ownedCosmeticIds, page.rewardCosmeticId);
            int owned = profile.Data.ownedCosmeticIds.Count;
            Assert.IsFalse(profile.AddSticker(page.stickers[0].stickerId), "A sticker is only collected once.");
            Assert.AreEqual(owned, profile.Data.ownedCosmeticIds.Count, "The page reward is given once.");
            profile.MarkStickerPlaced(page.stickers[0].stickerId);
            Assert.IsFalse(profile.IsStickerNew(page.stickers[0].stickerId));
        }

        [Test]
        public void Album_PagesFitTheScreen_AndEveryStickerIsObtainable()
        {
            var ids = new HashSet<string>();
            foreach (StickerPage page in _config.Album.Pages)
            {
                Assert.LessOrEqual(page.stickers.Count, 12, page.pageId + " fits the 4x3 grid.");
                foreach (StickerDefinition sticker in page.stickers)
                {
                    Assert.IsTrue(ids.Add(sticker.stickerId), "Duplicate sticker " + sticker.stickerId);
                    Assert.IsNotNull(sticker.icon, sticker.stickerId + " has a picture.");
                }
            }

            // Mission and gift stickers have a mission / gift that gives them.
            foreach (StickerPage page in _config.Album.Pages)
            {
                foreach (StickerDefinition sticker in page.stickers)
                {
                    if (sticker.source == StickerSource.Mission)
                    {
                        bool given = false;
                        foreach (MissionDefinition mission in _config.Missions.Missions)
                        {
                            given |= mission.RewardStickerId == sticker.stickerId;
                        }

                        Assert.IsTrue(given, sticker.stickerId + " has a mission.");
                    }

                    if (sticker.source == StickerSource.DailyGift)
                    {
                        bool given = false;
                        foreach (DailyGift gift in _config.Gifts.Gifts)
                        {
                            given |= gift.stickerId == sticker.stickerId;
                        }

                        Assert.IsTrue(given, sticker.stickerId + " is in a daily gift.");
                    }
                }
            }
        }

        // -----------------------------------------------------------------
        // Pet levels, Paw Level, saves
        // -----------------------------------------------------------------

        [Test]
        public void PetLevels_Curve_RewardsLooksOnly_GivenOnce()
        {
            PetLevelTable levels = _config.PetLevels;
            Assert.AreEqual(1, levels.LevelFor(0));
            Assert.AreEqual(2, levels.LevelFor(levels.XpForNext(1)));
            Assert.AreEqual(PetLevelTable.MaxLevel, levels.LevelFor(1000000));
            foreach (LevelReward reward in levels.Rewards)
            {
                StringAssert.IsMatch("^(fur_|dance_)", reward.cosmeticId, "Level rewards are colours and dances only.");
            }

            ProfileService profile = Profile();
            PetDefinition biscuit = profile.Pets.Find("biscuit");
            float speed = biscuit.Stats.speedMultiplier;
            profile.AddPetXp("biscuit", 100000);
            Assert.AreEqual(PetLevelTable.MaxLevel, profile.PetLevel("biscuit"));
            Assert.AreEqual(speed, biscuit.Stats.speedMultiplier, "Stats never change with level.");
            foreach (LevelReward reward in levels.Rewards)
            {
                CollectionAssert.Contains(profile.Data.ownedCosmeticIds, reward.cosmeticId);
            }

            int owned = profile.Data.ownedCosmeticIds.Count;
            profile.AddPetXp("biscuit", 100000);
            Assert.AreEqual(owned, profile.Data.ownedCosmeticIds.Count);
        }

        [Test]
        public void SaveV2_MigratesToV3_KeepingProgress()
        {
            string v2 = "{\"saveVersion\":2,\"pawCoins\":120,\"totalStars\":9,\"unlockedPetIds\":[\"biscuit\",\"luna\"],\"racesFinished\":4," +
                        "\"cupRecords\":[{\"cupId\":\"sunny_cup\",\"bestTrophy\":2}],\"ownedCosmeticIds\":[\"hat_party\"]}";
            SaveData data = JsonUtility.FromJson<SaveData>(v2);
            Assert.IsTrue(data.MigrateToCurrent());
            Assert.AreEqual(SaveData.CurrentSaveVersion, data.saveVersion);
            Assert.AreEqual(120, data.pawCoins);
            Assert.AreEqual(9, data.totalStars);
            CollectionAssert.Contains(data.unlockedPetIds, "luna");
            CollectionAssert.Contains(data.ownedCosmeticIds, "hat_party");
            Assert.IsNotNull(data.stickerIds);
            Assert.IsNotNull(data.missionDay);
            Assert.IsNotNull(data.letterHunt);
            Assert.AreEqual(0, data.pawLevel);
            Assert.IsFalse(data.MigrateToCurrent());
        }

        [Test]
        public void CorruptSave_GivesAFreshProfile_AndKeepsTheBrokenFile()
        {
            string file = "edgepals_p12_corrupt_" + Guid.NewGuid().ToString("N") + ".json";
            string path = Path.Combine(Application.persistentDataPath, file);
            File.WriteAllText(path, "{ this is not json ]]");
            try
            {
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("unreadable"));
                var save = new SaveService(file);
                save.Initialize();
                Assert.IsNotNull(save.Data);
                Assert.AreEqual(0, save.Data.pawCoins, "A fresh profile.");
                Assert.AreEqual(SaveData.CurrentSaveVersion, save.Data.saveVersion);
                Assert.IsTrue(File.Exists(path + ".corrupt"), "The broken file is kept aside.");
                ProfileService profile = Profile(save);
                Assert.IsTrue(profile.IsPetUnlocked(profile.Pets.Find("biscuit")), "The fresh profile works.");
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".corrupt");
                File.Delete(path + ".bak");
            }
        }

        [Test]
        public void GhostRun_SavesAndLoadsCompactly()
        {
            var ghost = new GhostRun();
            for (int i = 0; i < 400; i++)
            {
                ghost.Add(i * 2.5f, i % 3);
            }

            string path = Path.Combine(Application.temporaryCachePath, "ghost_test.dat");
            try
            {
                Assert.IsTrue(ghost.Save(path));
                Assert.Less(new FileInfo(path).Length, 400 * 5 + 64, "About 5 bytes a sample.");
                var loaded = new GhostRun();
                Assert.IsTrue(loaded.Load(path));
                Assert.AreEqual(400, loaded.Count);
                loaded.Sample(10f, out float distance, out int lane);
                Assert.AreEqual(100f, distance, 0.01f);
                Assert.AreEqual(40 % 3, lane);
                File.WriteAllText(path, "nonsense");
                Assert.IsFalse(loaded.Load(path), "A broken ghost is ignored.");
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
