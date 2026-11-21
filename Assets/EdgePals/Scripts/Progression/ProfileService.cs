using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.Utilities;

namespace EdgePals.Progression
{
    /// <summary>
    /// The one place progression changes (P10, P12): coins, stars, races finished, cup
    /// trophies, pet and cup unlocks, pet levels, stickers, daily missions and gift, the letter
    /// hunt, the chosen pet and difficulty, and the parent's online setting. UI never edits
    /// <see cref="SaveData"/> directly; it asks this service, which saves at safe points (end
    /// of a race, menu actions, app pause) and raises <see cref="Changed"/>. P12 parts live in
    /// the other ProfileService.*.cs files.
    ///
    /// Works on the bootstrap's <see cref="ISaveService"/>; a scene played on its own (and
    /// every test that does not opt in) gets an in-memory profile that is never written.
    /// </summary>
    public sealed partial class ProfileService : IGameService
    {
        private readonly ISaveService _save;
        private SaveData _memory;
        private PetCatalog _pets;
        private ProgressionConfig _progression;

        public ProfileService(ISaveService save, PetCatalog pets)
        {
            _save = save;
            _pets = pets;
        }

        /// <summary>Raised after any change (coins, unlocks, selection, settings).</summary>
        public event Action Changed;

        /// <summary>Raised once for each pet the moment it is unlocked.</summary>
        public event Action<PetDefinition> PetUnlocked;

        public SaveData Data
        {
            get
            {
                if (_save != null && _save.Data != null)
                {
                    return _save.Data;
                }

                return _memory ?? (_memory = new SaveData());
            }
        }

        public PetCatalog Pets => _pets;

        public bool IsPersistent => _save != null;

        public int Coins => Data.pawCoins;

        public int Stars => Data.totalStars;

        public int RacesFinished => Data.racesFinished;

        public void Initialize()
        {
            if (_save != null)
            {
                _save.DataLoaded += HandleLoaded;
            }

            UnlockEarnedPets(false);
            UnlockEarnedCups(false);
        }

        public void Shutdown()
        {
            if (_save != null)
            {
                _save.DataLoaded -= HandleLoaded;
            }

            Changed = null;
            PetUnlocked = null;
            _celebrations.Clear();
        }

        public void SetPetCatalog(PetCatalog pets)
        {
            _pets = pets;
            UnlockEarnedPets(false);
        }

        /// <summary>The registered service, or an in-memory one (scenes and tests without the bootstrap).</summary>
        public static ProfileService Ensure(PetCatalog pets = null)
        {
            if (ServiceLocator.TryGet(out ProfileService profile))
            {
                if (profile._pets == null && pets != null)
                {
                    profile.SetPetCatalog(pets);
                }

                return profile;
            }

            ServiceLocator.TryGet(out ISaveService save);
            profile = new ProfileService(save, pets);
            profile.Initialize();
            ServiceLocator.Register(profile);
            return profile;
        }

        private void HandleLoaded(SaveData data)
        {
            UnlockEarnedPets(false);
            UnlockEarnedCups(false);
            Changed?.Invoke();
        }

        // -----------------------------------------------------------------
        // Coins
        // -----------------------------------------------------------------

        public bool CanAfford(int price)
        {
            return price <= Data.pawCoins;
        }

        /// <summary>Spends coins if there are enough. Coins are only ever earned in play.</summary>
        public bool TrySpendCoins(int price)
        {
            if (price < 0 || price > Data.pawCoins)
            {
                return false;
            }

            Data.pawCoins -= price;
            Commit();
            return true;
        }

        public void AddCoins(int coins)
        {
            if (coins <= 0)
            {
                return;
            }

            Data.pawCoins += coins;
            Commit();
        }

        // -----------------------------------------------------------------
        // Pets
        // -----------------------------------------------------------------

        /// <summary>The pet the player races with: the saved choice if it is unlocked, else the default pet.</summary>
        public PetDefinition SelectedPet
        {
            get
            {
                if (_pets == null)
                {
                    return null;
                }

                PetDefinition chosen = _pets.Find(Data.selectedPetId);
                return chosen != null && IsPetUnlocked(chosen) ? chosen : _pets.DefaultPet;
            }
        }

        public bool SelectPet(string petId)
        {
            PetDefinition pet = _pets != null ? _pets.Find(petId) : null;
            if (pet == null || !IsPetUnlocked(pet))
            {
                return false;
            }

            if (Data.selectedPetId != petId)
            {
                Data.selectedPetId = petId;
                Commit();
            }

            return true;
        }

        public bool IsPetUnlocked(PetDefinition pet)
        {
            if (pet == null)
            {
                return false;
            }

            UnlockRule rule = RuleFor(pet);
            bool free = rule != null ? rule.condition == UnlockCondition.Free : pet.UnlockRule == PetUnlockRule.Free;
            return free || Data.IsPetUnlocked(pet.PetId);
        }

        /// <summary>How far the player is towards a locked pet's milestone (same unit as UnlockAmount).</summary>
        public int UnlockProgress(PetDefinition pet)
        {
            if (pet == null)
            {
                return 0;
            }

            UnlockRule rule = RuleFor(pet);
            if (rule != null)
            {
                return RuleProgress(rule);
            }

            switch (pet.UnlockRule)
            {
                case PetUnlockRule.FinishRaces:
                    return Data.racesFinished;
                case PetUnlockRule.CollectStars:
                    return Data.totalStars;
                case PetUnlockRule.WinCupTrophies:
                    return TrophyCount;
                default:
                    return pet.UnlockAmount;
            }
        }

        private void UnlockEarnedPets(bool announce)
        {
            if (_pets == null)
            {
                return;
            }

            IReadOnlyList<PetDefinition> pets = _pets.Pets;
            for (int i = 0; i < pets.Count; i++)
            {
                PetDefinition pet = pets[i];
                if (pet == null || Data.IsPetUnlocked(pet.PetId))
                {
                    continue;
                }

                UnlockRule rule = RuleFor(pet);
                bool free = rule != null ? rule.condition == UnlockCondition.Free : pet.UnlockRule == PetUnlockRule.Free;
                bool earned = free || (rule != null ? RuleMet(rule) : UnlockProgress(pet) >= pet.UnlockAmount);
                if (earned)
                {
                    Data.UnlockPet(pet.PetId);
                    if (announce && !free)
                    {
                        GameLog.Info("Pet unlocked: " + pet.DisplayName + ".");
                        Celebrate(CelebrationKind.PetUnlocked, pet.PetId);
                        PetUnlocked?.Invoke(pet);
                    }
                }
            }
        }


        // -----------------------------------------------------------------
        // Races and cups
        // -----------------------------------------------------------------

        /// <summary>Banks a finished race: the player's coins and stars, the race count and the track record.</summary>
        public void RecordRace(RaceResults results)
        {
            if (results == null)
            {
                return;
            }

            RacerResult player = results.PlayerResult;
            // The race's own totals (power-up multipliers included), not the score's counters.
            Data.pawCoins += Math.Max(0, results.PawCoins);
            Data.totalStars += Math.Max(0, results.Stars);
            Data.racesFinished++;

            if (!results.IsEndless && player.Finished)
            {
                TrackRecord record = Data.GetOrCreateTrackRecord(results.TrackId);
                if (record.bestTimeSeconds <= 0f || player.FinishTime < record.bestTimeSeconds)
                {
                    record.bestTimeSeconds = player.FinishTime;
                }

                record.bestStars = Math.Max(record.bestStars, player.Stats.Stars);
            }

            Commit();
        }

        /// <summary>Banks a finished cup: its trophy (if better than before) and the trophy coin bonus.</summary>
        public void RecordCup(string cupId, TrophyTier trophy, int bonusCoins)
        {
            CupRecord record = Data.GetOrCreateCupRecord(cupId);
            record.bestTrophy = Math.Max(record.bestTrophy, (int)trophy);
            Data.pawCoins += Math.Max(0, bonusCoins);
            Commit();
        }

        /// <summary>The best trophy earned in a cup, or -1.</summary>
        public int BestTrophy(string cupId)
        {
            for (int i = 0; i < Data.cupRecords.Count; i++)
            {
                if (Data.cupRecords[i].cupId == cupId)
                {
                    return Data.cupRecords[i].bestTrophy;
                }
            }

            return -1;
        }

        /// <summary>Most stars collected in one run of a track (0 if never finished).</summary>
        public int BestStars(string trackId)
        {
            for (int i = 0; i < Data.trackRecords.Count; i++)
            {
                if (Data.trackRecords[i].trackId == trackId)
                {
                    return Data.trackRecords[i].bestStars;
                }
            }

            return 0;
        }

        /// <summary>Cups with a bronze trophy or better.</summary>
        public int TrophyCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Data.cupRecords.Count; i++)
                {
                    if (Data.cupRecords[i].bestTrophy >= (int)TrophyTier.Bronze)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// A cup is open when its unlock rule is met (P12), or - without a rule - when it needs
        /// no other cup or the cup it needs has been finished.
        /// </summary>
        public bool IsCupUnlocked(CupDefinition cup)
        {
            if (cup == null)
            {
                return false;
            }

            UnlockRule rule = Progression != null && Progression.Unlocks != null ? Progression.Unlocks.Find(UnlockTarget.Cup, cup.CupId) : null;
            if (rule != null)
            {
                return RuleMet(rule);
            }

            return string.IsNullOrEmpty(cup.RequiresCupId) || BestTrophy(cup.RequiresCupId) >= 0;
        }

        // -----------------------------------------------------------------
        // Choices and parent settings
        // -----------------------------------------------------------------

        public AiSkillTier Difficulty
        {
            get => (AiSkillTier)Data.selectedDifficulty;
            set
            {
                if ((int)value == Data.selectedDifficulty)
                {
                    return;
                }

                Data.selectedDifficulty = (int)value;
                Commit();
            }
        }

        /// <summary>Online play. Only the parent area (behind the adult gate) changes this.</summary>
        public bool OnlineAllowed
        {
            get => Data.onlinePlayAllowed;
            set
            {
                if (value == Data.onlinePlayAllowed)
                {
                    return;
                }

                Data.onlinePlayAllowed = value;
                Commit();
            }
        }

        /// <summary>Wipes all progress (parent area only, after a confirm).</summary>
        public void ResetProgress()
        {
            if (_save != null)
            {
                _save.ResetProgress();
            }
            else
            {
                _memory = new SaveData();
            }

            UnlockEarnedPets(false);
            UnlockEarnedCups(false);
            _celebrations.Clear();
            Commit();
        }

        /// <summary>Saves and tells listeners. Also unlocks any pet or cup whose milestone was just reached.</summary>
        public void Commit()
        {
            UnlockEarnedPets(true);
            UnlockEarnedCups(true);
            if (_save != null)
            {
                _save.Save();
            }

            Changed?.Invoke();
        }
    }
}
