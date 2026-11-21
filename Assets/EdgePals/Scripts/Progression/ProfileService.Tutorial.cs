using EdgePals.Data;

namespace EdgePals.Progression
{
    /// <summary>
    /// P15: onboarding state - Puppy School (the tutorial), the gentle first real race and the
    /// first-time power-up hints. Kept in the save file (v4), not PlayerPrefs, because it is
    /// progression: a child who has done the tutorial should never be forced through it again.
    /// </summary>
    public sealed partial class ProfileService
    {
        /// <summary>Puppy School was finished or skipped.</summary>
        public bool TutorialDone => Data.tutorialDone;

        /// <summary>The first real race after the tutorial has been run.</summary>
        public bool FirstRealRaceDone => Data.firstRealRaceDone;

        public void MarkTutorialDone()
        {
            if (!Data.tutorialDone)
            {
                Data.tutorialDone = true;
                Commit();
            }
        }

        public void MarkFirstRealRaceDone()
        {
            if (!Data.firstRealRaceDone)
            {
                Data.firstRealRaceDone = true;
                Commit();
            }
        }

        public bool HasSeenHint(string hintId)
        {
            return string.IsNullOrEmpty(hintId) || Data.seenHintIds.Contains(hintId);
        }

        /// <summary>
        /// Records a first-time hint as shown. Returns false if it had been shown already.
        /// Not written to disk here: hints appear mid-race, so the file is saved with the race
        /// itself when it is banked (no disk work or JSON garbage while the child is running).
        /// </summary>
        public bool MarkHintSeen(string hintId)
        {
            if (HasSeenHint(hintId))
            {
                return false;
            }

            Data.seenHintIds.Add(hintId);
            return true;
        }
    }
}
