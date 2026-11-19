using System;
using System.Collections.Generic;

namespace EdgePals.Data
{
    /// <summary>
    /// Best time and star rating earned on one track.
    /// </summary>
    [Serializable]
    public class TrackRecord
    {
        /// <summary>Identifier of the track this record belongs to.</summary>
        public string trackId = string.Empty;

        /// <summary>Best finish time in seconds. 0 means "not finished yet".</summary>
        public float bestTimeSeconds;

        /// <summary>Best star rating earned on this track.</summary>
        public int bestStars;
    }

    /// <summary>What one pet is wearing (P10). Empty strings mean "nothing in that slot".</summary>
    [Serializable]
    public class PetLoadout
    {
        public string petId = string.Empty;

        /// <summary>Equipped cosmetic id per slot, indexed by (int)CosmeticSlot.</summary>
        public List<string> equipped = new List<string>();

        public string Get(int slot)
        {
            return slot >= 0 && slot < equipped.Count && equipped[slot] != null ? equipped[slot] : string.Empty;
        }

        public void Set(int slot, string itemId)
        {
            while (equipped.Count <= slot)
            {
                equipped.Add(string.Empty);
            }

            equipped[slot] = itemId ?? string.Empty;
        }
    }

    /// <summary>Best trophy earned in one Grand Prix cup (P10). -1 = none yet.</summary>
    [Serializable]
    public class CupRecord
    {
        public string cupId = string.Empty;
        public int bestTrophy = -1;
    }

    /// <summary>XP of one pet (P12). The level is derived from it.</summary>
    [Serializable]
    public class PetProgress
    {
        public string petId = string.Empty;
        public int xp;
    }

    /// <summary>Today's three daily missions and how far each has got (P12).</summary>
    [Serializable]
    public class MissionDay
    {
        /// <summary>yyyymmdd the missions belong to. A new date means new missions; nothing is lost.</summary>
        public int dayKey;

        public List<string> missionIds = new List<string>();
        public List<int> progress = new List<int>();
        public List<bool> done = new List<bool>();

        /// <summary>The "all three done" Paw Level bonus was given for this day.</summary>
        public bool allDoneRewarded;
    }

    /// <summary>The P-A-W-S letter hunt (P12). Letters found stay found until the set is complete.</summary>
    [Serializable]
    public class LetterHunt
    {
        /// <summary>Bit per letter found: P=1, A=2, W=4, S=8.</summary>
        public int foundMask;

        /// <summary>Week number the last full set was completed in (one set per week).</summary>
        public int completedWeek = -1;

        /// <summary>Full sets completed ever.</summary>
        public int setsCompleted;
    }

    /// <summary>
    /// The complete persistent player profile, serialised to JSON on disk by SaveService.
    ///
    /// Field names are lowerCamelCase because Unity's JsonUtility serialises fields
    /// verbatim; renaming a field breaks existing saves, so bump
    /// <see cref="CurrentSaveVersion"/> and migrate instead.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>Increment whenever the shape of this class changes.</summary>
        /// <remarks>2 (P10): cosmetics, loadouts, difficulty, parent settings, cup trophies, races finished.
        /// 3 (P12): pet XP, stickers, daily missions, Paw Level, daily gift, letter hunt, unlocked cups,
        /// completed album pages, pet level rewards, Endless best.</remarks>
        public const int CurrentSaveVersion = 4;

        /// <summary>Version this file was written with, used for migration.</summary>
        public int saveVersion = CurrentSaveVersion;

        /// <summary>Soft currency earned from races.</summary>
        public int pawCoins;

        /// <summary>Lifetime total of stars collected.</summary>
        public int totalStars;

        /// <summary>Identifier of the pet the player last raced with.</summary>
        public string selectedPetId = string.Empty;

        /// <summary>Identifiers of every pet the player owns.</summary>
        public List<string> unlockedPetIds = new List<string>();

        /// <summary>Per-track best results.</summary>
        public List<TrackRecord> trackRecords = new List<TrackRecord>();

        /// <summary>Unix time (UTC seconds) of the last successful write.</summary>
        public long lastSavedUnixTime;

        // ----- Version 2 (P10) -----

        /// <summary>Cosmetic items bought with Paw Coins.</summary>
        public List<string> ownedCosmeticIds = new List<string>();

        /// <summary>Cosmetic items the player has already looked at (no "new" badge).</summary>
        public List<string> seenCosmeticIds = new List<string>();

        /// <summary>What each pet is wearing.</summary>
        public List<PetLoadout> petLoadouts = new List<PetLoadout>();

        /// <summary>Rival difficulty last chosen: 0 Easy, 1 Normal, 2 Hard (AiSkillTier).</summary>
        public int selectedDifficulty = 1;

        /// <summary>Online play, switched on only by a parent in the parent area. Off by default.</summary>
        public bool onlinePlayAllowed;

        /// <summary>Races finished, any mode (pet unlock milestone).</summary>
        public int racesFinished;

        /// <summary>Best trophy per Grand Prix cup.</summary>
        public List<CupRecord> cupRecords = new List<CupRecord>();

        // ----- Version 3 (P12) -----

        /// <summary>XP per pet.</summary>
        public List<PetProgress> petProgress = new List<PetProgress>();

        /// <summary>Stickers collected.</summary>
        public List<string> stickerIds = new List<string>();

        /// <summary>Stickers already stuck in the album (the rest get the placing animation).</summary>
        public List<string> placedStickerIds = new List<string>();

        /// <summary>Album pages whose reward has been given.</summary>
        public List<string> completedPageIds = new List<string>();

        /// <summary>Cups that have been opened (so each is celebrated once).</summary>
        public List<string> unlockedCupIds = new List<string>();

        /// <summary>Pet level rewards given, as "petId:level".</summary>
        public List<string> levelRewardsGiven = new List<string>();

        /// <summary>Today's missions.</summary>
        public MissionDay missionDay = new MissionDay();

        /// <summary>Times all three daily missions were done (0 to the max); score multiplier hook.</summary>
        public int pawLevel;

        /// <summary>yyyymmdd of the last daily gift opened.</summary>
        public int lastGiftDayKey;

        public LetterHunt letterHunt = new LetterHunt();

        /// <summary>Best Endless score and distance (the ghost run itself lives in its own file).</summary>
        public int endlessBestScore;
        public float endlessBestDistance;

        // ----- Version 4 (P15) -----

        /// <summary>Puppy School (the tutorial) finished or skipped once; it no longer starts on its own.</summary>
        public bool tutorialDone;

        /// <summary>The first real race after the tutorial has been run (it uses Easy bots and extra catch-up).</summary>
        public bool firstRealRaceDone;

        /// <summary>First-time hints already shown (power-up ids), so each is shown only once.</summary>
        public List<string> seenHintIds = new List<string>();

        public PetProgress GetOrCreatePetProgress(string petId)
        {
            for (int i = 0; i < petProgress.Count; i++)
            {
                if (string.Equals(petProgress[i].petId, petId, StringComparison.Ordinal))
                {
                    return petProgress[i];
                }
            }

            var progressEntry = new PetProgress { petId = petId ?? string.Empty };
            petProgress.Add(progressEntry);
            return progressEntry;
        }

        public PetLoadout GetOrCreateLoadout(string petId)
        {
            for (int i = 0; i < petLoadouts.Count; i++)
            {
                if (string.Equals(petLoadouts[i].petId, petId, StringComparison.Ordinal))
                {
                    return petLoadouts[i];
                }
            }

            var loadout = new PetLoadout { petId = petId ?? string.Empty };
            petLoadouts.Add(loadout);
            return loadout;
        }

        public CupRecord GetOrCreateCupRecord(string cupId)
        {
            for (int i = 0; i < cupRecords.Count; i++)
            {
                if (string.Equals(cupRecords[i].cupId, cupId, StringComparison.Ordinal))
                {
                    return cupRecords[i];
                }
            }

            var record = new CupRecord { cupId = cupId ?? string.Empty };
            cupRecords.Add(record);
            return record;
        }

        /// <summary>
        /// Upgrades a file written by an older build to the current layout. Returns true if
        /// anything changed. Called by SaveService right after loading.
        /// </summary>
        public bool MigrateToCurrent()
        {
            if (saveVersion >= CurrentSaveVersion)
            {
                return false;
            }

            if (saveVersion < 2)
            {
                // v1 files have no P10 fields: JsonUtility leaves them at their initial values,
                // which are the right defaults (nothing owned, Normal bots, online off). Races
                // finished before v2 are inferred from the track records so early unlocks are kept.
                int finished = 0;
                if (trackRecords != null)
                {
                    for (int i = 0; i < trackRecords.Count; i++)
                    {
                        if (trackRecords[i] != null && trackRecords[i].bestTimeSeconds > 0f)
                        {
                            finished++;
                        }
                    }
                }

                racesFinished = Math.Max(racesFinished, finished);
                selectedDifficulty = 1;
                onlinePlayAllowed = false;
            }

            if (saveVersion < 3)
            {
                // v2 files have no P12 fields: JsonUtility leaves them empty, which is right
                // (no stickers, level 1 pets, fresh missions). Cups already open are recorded
                // as unlocked by the profile on load, so they are not celebrated again.
                pawLevel = 0;
                lastGiftDayKey = 0;
            }

            if (saveVersion < 4)
            {
                // Players who already raced never see the tutorial or the gentle first race again.
                bool veteran = racesFinished > 0;
                tutorialDone = veteran;
                firstRealRaceDone = veteran;
            }

            saveVersion = CurrentSaveVersion;
            SanitiseAfterLoad();
            return true;
        }

        /// <summary>
        /// Returns the record for <paramref name="trackId"/>, creating it if needed.
        /// Never returns null so callers do not have to branch.
        /// </summary>
        public TrackRecord GetOrCreateTrackRecord(string trackId)
        {
            if (string.IsNullOrEmpty(trackId))
            {
                trackId = "unknown";
            }

            for (int i = 0; i < trackRecords.Count; i++)
            {
                if (string.Equals(trackRecords[i].trackId, trackId, StringComparison.Ordinal))
                {
                    return trackRecords[i];
                }
            }

            var record = new TrackRecord { trackId = trackId };
            trackRecords.Add(record);
            return record;
        }

        /// <summary>True if the player owns the given pet.</summary>
        public bool IsPetUnlocked(string petId)
        {
            return !string.IsNullOrEmpty(petId) && unlockedPetIds.Contains(petId);
        }

        /// <summary>Adds a pet to the owned list. Returns false if it was already owned.</summary>
        public bool UnlockPet(string petId)
        {
            if (string.IsNullOrEmpty(petId) || unlockedPetIds.Contains(petId))
            {
                return false;
            }

            unlockedPetIds.Add(petId);
            return true;
        }

        /// <summary>
        /// Repairs a file that was hand-edited or written by an older build,
        /// so the rest of the game can assume the data is sane.
        /// </summary>
        public void SanitiseAfterLoad()
        {
            if (unlockedPetIds == null)
            {
                unlockedPetIds = new List<string>();
            }

            if (trackRecords == null)
            {
                trackRecords = new List<TrackRecord>();
            }

            if (selectedPetId == null)
            {
                selectedPetId = string.Empty;
            }

            if (pawCoins < 0)
            {
                pawCoins = 0;
            }

            if (totalStars < 0)
            {
                totalStars = 0;
            }

            ownedCosmeticIds = ownedCosmeticIds ?? new List<string>();
            seenCosmeticIds = seenCosmeticIds ?? new List<string>();
            petLoadouts = petLoadouts ?? new List<PetLoadout>();
            cupRecords = cupRecords ?? new List<CupRecord>();
            for (int i = petLoadouts.Count - 1; i >= 0; i--)
            {
                if (petLoadouts[i] == null)
                {
                    petLoadouts.RemoveAt(i);
                }
                else if (petLoadouts[i].equipped == null)
                {
                    petLoadouts[i].equipped = new List<string>();
                }
            }

            if (selectedDifficulty < 0 || selectedDifficulty > 2)
            {
                selectedDifficulty = 1;
            }

            if (racesFinished < 0)
            {
                racesFinished = 0;
            }

            petProgress = petProgress ?? new List<PetProgress>();
            petProgress.RemoveAll(p => p == null);
            stickerIds = stickerIds ?? new List<string>();
            placedStickerIds = placedStickerIds ?? new List<string>();
            completedPageIds = completedPageIds ?? new List<string>();
            unlockedCupIds = unlockedCupIds ?? new List<string>();
            levelRewardsGiven = levelRewardsGiven ?? new List<string>();
            missionDay = missionDay ?? new MissionDay();
            missionDay.missionIds = missionDay.missionIds ?? new List<string>();
            missionDay.progress = missionDay.progress ?? new List<int>();
            missionDay.done = missionDay.done ?? new List<bool>();
            letterHunt = letterHunt ?? new LetterHunt();
            pawLevel = Math.Max(0, pawLevel);
            endlessBestScore = Math.Max(0, endlessBestScore);
            seenHintIds = seenHintIds ?? new List<string>();
        }
    }
}
