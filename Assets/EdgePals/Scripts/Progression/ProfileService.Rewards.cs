using System;
using EdgePals.Data;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.Utilities;

namespace EdgePals.Progression
{
    /// <summary>What happened in one race beyond the results table (counted by the race tracker).</summary>
    public struct RaceTally
    {
        public int Jumps;
        public int Slides;

        /// <summary>Golden paws picked up this race: bit per paw index on the track.</summary>
        public int PawMask;

        /// <summary>Letter found this race (0 P, 1 A, 2 W, 3 S), or -1.</summary>
        public int Letter;

        /// <summary>Track the paws belong to.</summary>
        public string TrackId;

        public static RaceTally Empty => new RaceTally { Letter = -1 };
    }

    /// <summary>P12: banking a race - coins, stars, pet XP and levels, cup trophies, Endless best.</summary>
    public sealed partial class ProfileService
    {
        /// <summary>The last race's reward (for the results screen).</summary>
        public RaceReward LastReward { get; private set; }

        /// <summary>Pet that earned the last race's XP, its level before and after.</summary>
        public string LastXpPetId { get; private set; } = string.Empty;
        public int LastLevelBefore { get; private set; } = 1;
        public int LastLevelAfter { get; private set; } = 1;

        /// <summary>The last Endless run beat the personal best.</summary>
        public bool LastRaceNewBest { get; private set; }

        /// <summary>
        /// Banks a finished race (end of race = a save point): the reward from the table, pet
        /// XP, golden paws and letters found, daily mission progress, the Endless best, and -
        /// on the last round of a cup - the trophy, its bonus and its sticker.
        /// </summary>
        public RaceReward CompleteRace(RaceResults results, RaceTally tally, RaceSession session)
        {
            LastRaceNewBest = false;
            if (results == null)
            {
                return default;
            }

            RewardTable table = Progression != null ? Progression.Rewards : null;
            RaceReward reward = table != null
                ? table.Calculate(results)
                : new RaceReward { CollectedCoins = Math.Max(0, results.PawCoins) };

            RacerResult player = results.PlayerResult;
            bool cupDone = session != null && session.Mode == GameModeType.Cup && session.IsComplete && session.Cup != null;
            if (cupDone)
            {
                reward.TrophyCoins = table != null ? table.TrophyCoins(session.PlayerTrophy) : RaceSession.TrophyCoinBonus[(int)session.PlayerTrophy];
            }

            Data.pawCoins += reward.TotalCoins - reward.TrophyCoins;
            Data.totalStars += table != null ? reward.Stars : Math.Max(0, results.Stars);
            Data.racesFinished++;

            if (!results.IsEndless && player.Finished)
            {
                TrackRecord record = Data.GetOrCreateTrackRecord(results.TrackId);
                if (record.bestTimeSeconds <= 0f || player.FinishTime < record.bestTimeSeconds)
                {
                    record.bestTimeSeconds = player.FinishTime;
                }

                record.bestStars = Math.Max(record.bestStars, reward.Stars);
            }

            if (results.IsEndless && player.Stats.Score > Data.endlessBestScore)
            {
                Data.endlessBestScore = player.Stats.Score;
                Data.endlessBestDistance = player.DistanceTravelled;
                LastRaceNewBest = true;
            }

            string petId = !string.IsNullOrEmpty(player.PetId) ? player.PetId : session != null ? session.PlayerPetId : string.Empty;
            AddPetXp(petId, reward.Xp);
            BankPickups(tally);
            AddMissionProgress(results, tally, session);

            if (cupDone)
            {
                RecordCup(session.Cup.CupId, session.PlayerTrophy, reward.TrophyCoins);
                AddStickerInternal(TrophyStickerId(session.Cup.CupId));
            }

            LastReward = reward;
            GameLog.Info("Race banked: +" + reward.TotalCoins + " coins, +" + reward.Stars + " stars, +" + reward.Xp + " XP.");
            Commit();
            return reward;
        }

        /// <summary>Golden paws and a letter found in a race the child left early (menu exit = a save point).</summary>
        public void BankPickupsOnly(RaceTally tally)
        {
            if (tally.PawMask == 0 && tally.Letter < 0)
            {
                return;
            }

            BankPickups(tally);
            Commit();
        }

        private void BankPickups(RaceTally tally)
        {
            if (!string.IsNullOrEmpty(tally.TrackId))
            {
                for (int i = 0; i < 8; i++)
                {
                    if ((tally.PawMask & (1 << i)) != 0)
                    {
                        AddStickerInternal(StickerAlbum.PawStickerId(tally.TrackId, i));
                    }
                }
            }

            if (tally.Letter >= 0)
            {
                FindLetter(tally.Letter);
            }
        }

        public static string TrophyStickerId(string cupId)
        {
            return "trophy." + cupId;
        }

        // -----------------------------------------------------------------
        // Pet levels
        // -----------------------------------------------------------------

        public int PetXp(string petId)
        {
            for (int i = 0; i < Data.petProgress.Count; i++)
            {
                if (Data.petProgress[i].petId == petId)
                {
                    return Data.petProgress[i].xp;
                }
            }

            return 0;
        }

        public int PetLevel(string petId)
        {
            PetLevelTable levels = Progression != null ? Progression.PetLevels : null;
            return levels != null ? levels.LevelFor(PetXp(petId)) : 1;
        }

        public int HighestPetLevel
        {
            get
            {
                int best = 1;
                for (int i = 0; i < Data.petProgress.Count; i++)
                {
                    best = Math.Max(best, PetLevel(Data.petProgress[i].petId));
                }

                return best;
            }
        }

        /// <summary>Adds XP to a pet; every new level is celebrated and its cosmetic (if any) given.</summary>
        public void AddPetXp(string petId, int xp)
        {
            LastXpPetId = petId ?? string.Empty;
            LastLevelBefore = LastLevelAfter = PetLevel(petId);
            if (string.IsNullOrEmpty(petId) || xp <= 0)
            {
                return;
            }

            PetProgress progress = Data.GetOrCreatePetProgress(petId);
            progress.xp += xp;
            int after = PetLevel(petId);
            LastLevelAfter = after;
            PetLevelTable levels = Progression != null ? Progression.PetLevels : null;
            for (int level = LastLevelBefore + 1; level <= after; level++)
            {
                string cosmetic = null;
                if (levels != null)
                {
                    for (int r = 0; r < levels.Rewards.Count; r++)
                    {
                        LevelReward levelReward = levels.Rewards[r];
                        string key = petId + ":" + levelReward.level;
                        if (levelReward.level == level && !Data.levelRewardsGiven.Contains(key))
                        {
                            Data.levelRewardsGiven.Add(key);
                            if (GiveCosmetic(levelReward.cosmeticId))
                            {
                                cosmetic = levelReward.cosmeticId;
                            }
                        }
                    }
                }

                Celebrate(CelebrationKind.PetLevelUp, petId, level, cosmetic);
            }
        }

        /// <summary>Gives a wardrobe item for free (rewards). False if it was already owned or empty.</summary>
        public bool GiveCosmetic(string cosmeticId)
        {
            if (string.IsNullOrEmpty(cosmeticId) || Data.ownedCosmeticIds.Contains(cosmeticId))
            {
                return false;
            }

            Data.ownedCosmeticIds.Add(cosmeticId);
            return true;
        }

        // -----------------------------------------------------------------
        // Paw Level (score multiplier, P08's hook)
        // -----------------------------------------------------------------

        public int PawLevel => Data.pawLevel;

        /// <summary>Score multiplier from the Paw Level: 1 + level x step, capped (x2 at level 10).</summary>
        public float ScoreMultiplier
        {
            get
            {
                ProgressionConfig config = Progression;
                if (config == null)
                {
                    return 1f;
                }

                int level = Math.Min(Data.pawLevel, config.MaxPawLevel);
                return 1f + level * config.PawLevelStep;
            }
        }
    }
}
