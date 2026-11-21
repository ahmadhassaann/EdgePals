using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Session;
using EdgePals.Utilities;

namespace EdgePals.Progression
{
    /// <summary>Something worth a celebration popup when the child is back in the menu.</summary>
    public enum CelebrationKind
    {
        PetUnlocked = 0,
        CupUnlocked = 1,
        PageComplete = 2,
        PetLevelUp = 3,
        AllMissionsDone = 4,
        LetterSetComplete = 5,
        MissionDone = 6
    }

    /// <summary>A queued celebration: plain data, the menu turns it into text and an icon.</summary>
    public struct Celebration
    {
        public CelebrationKind Kind;

        /// <summary>Pet, cup, page or mission id.</summary>
        public string Id;

        /// <summary>Level (level-ups), Paw Level (all missions done), coins (missions, letters).</summary>
        public int Amount;

        /// <summary>Wardrobe item given with it, if any.</summary>
        public string CosmeticId;
    }

    /// <summary>P12: unlock rules (pets and cups) and the celebration queue.</summary>
    public sealed partial class ProfileService
    {
        private readonly Queue<Celebration> _celebrations = new Queue<Celebration>(8);

        /// <summary>The P12 rules: set explicitly, else taken from the registered session catalog.</summary>
        public ProgressionConfig Progression
        {
            get
            {
                if (_progression == null && ServiceLocator.TryGet(out SessionCatalog catalog) && catalog != null)
                {
                    _progression = catalog.Progression;
                }

                return _progression;
            }
        }

        public void SetProgression(ProgressionConfig config)
        {
            _progression = config;
            UnlockEarnedPets(false);
            UnlockEarnedCups(false);
        }

        /// <summary>Raised when something is queued for celebrating.</summary>
        public event System.Action<Celebration> Celebrated;

        public int PendingCelebrations => _celebrations.Count;

        /// <summary>The next thing to celebrate (unlocks, level-ups, finished pages...), or false.</summary>
        public bool TryTakeCelebration(out Celebration celebration)
        {
            if (_celebrations.Count > 0)
            {
                celebration = _celebrations.Dequeue();
                return true;
            }

            celebration = default;
            return false;
        }

        /// <summary>
        /// The next pet unlocked since the menu last asked, or null (P10 API, kept for callers
        /// that only care about pets; it takes that pet's celebration out of the queue).
        /// </summary>
        public PetDefinition TakeNewlyUnlocked()
        {
            PetDefinition found = null;
            int count = _celebrations.Count;
            for (int i = 0; i < count; i++)
            {
                Celebration next = _celebrations.Dequeue();
                if (found == null && next.Kind == CelebrationKind.PetUnlocked)
                {
                    found = _pets != null ? _pets.Find(next.Id) : null;
                    if (found != null)
                    {
                        continue;
                    }
                }

                _celebrations.Enqueue(next);
            }

            return found;
        }

        private void Celebrate(CelebrationKind kind, string id, int amount = 0, string cosmeticId = null)
        {
            var celebration = new Celebration { Kind = kind, Id = id, Amount = amount, CosmeticId = cosmeticId };
            _celebrations.Enqueue(celebration);
            Celebrated?.Invoke(celebration);
        }

        // -----------------------------------------------------------------
        // Rules
        // -----------------------------------------------------------------

        public UnlockRule RuleFor(PetDefinition pet)
        {
            return pet != null && Progression != null && Progression.Unlocks != null ? Progression.Unlocks.Find(UnlockTarget.Pet, pet.PetId) : null;
        }

        public UnlockRule RuleForCup(CupDefinition cup)
        {
            return cup != null && Progression != null && Progression.Unlocks != null ? Progression.Unlocks.Find(UnlockTarget.Cup, cup.CupId) : null;
        }

        public bool RuleMet(UnlockRule rule)
        {
            if (rule == null)
            {
                return false;
            }

            switch (rule.condition)
            {
                case UnlockCondition.Free:
                    return true;
                case UnlockCondition.FinishCup:
                    return BestTrophy(rule.conditionId) >= 0;
                case UnlockCondition.StickerPage:
                    return Data.completedPageIds.Contains(rule.conditionId) || IsPageComplete(rule.conditionId);
                default:
                    return RuleProgress(rule) >= RuleTarget(rule);
            }
        }

        /// <summary>Progress towards a rule, in the same unit as <see cref="RuleTarget"/>.</summary>
        public int RuleProgress(UnlockRule rule)
        {
            if (rule == null)
            {
                return 0;
            }

            switch (rule.condition)
            {
                case UnlockCondition.TotalStars:
                    return Data.totalStars;
                case UnlockCondition.PetLevel:
                    return HighestPetLevel;
                case UnlockCondition.RacesFinished:
                    return Data.racesFinished;
                case UnlockCondition.FinishCup:
                    return BestTrophy(rule.conditionId) >= 0 ? 1 : 0;
                case UnlockCondition.StickerPage:
                    return PageStickerCount(rule.conditionId);
                default:
                    return 1;
            }
        }

        public int RuleTarget(UnlockRule rule)
        {
            if (rule == null)
            {
                return 1;
            }

            switch (rule.condition)
            {
                case UnlockCondition.TotalStars:
                case UnlockCondition.PetLevel:
                case UnlockCondition.RacesFinished:
                    return System.Math.Max(1, rule.amount);
                case UnlockCondition.StickerPage:
                    StickerPage page = Progression != null && Progression.Album != null ? Progression.Album.FindPage(rule.conditionId) : null;
                    return page != null ? page.stickers.Count : 1;
                default:
                    return 1;
            }
        }

        private void UnlockEarnedCups(bool announce)
        {
            if (!ServiceLocator.TryGet(out SessionCatalog catalog) || catalog == null)
            {
                return;
            }

            IReadOnlyList<CupDefinition> cups = catalog.Cups;
            for (int i = 0; i < cups.Count; i++)
            {
                CupDefinition cup = cups[i];
                if (cup == null || Data.unlockedCupIds.Contains(cup.CupId) || !IsCupUnlocked(cup))
                {
                    continue;
                }

                Data.unlockedCupIds.Add(cup.CupId);
                UnlockRule rule = RuleForCup(cup);
                bool free = rule != null ? rule.condition == UnlockCondition.Free : string.IsNullOrEmpty(cup.RequiresCupId);
                if (announce && !free)
                {
                    GameLog.Info("Cup unlocked: " + cup.DisplayName + ".");
                    Celebrate(CelebrationKind.CupUnlocked, cup.CupId);
                }
            }
        }
    }
}
