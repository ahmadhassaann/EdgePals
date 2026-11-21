using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>A cosmetic a pet earns at a level.</summary>
    [Serializable]
    public sealed class LevelReward
    {
        [Tooltip("Level that earns it.")]
        [Range(2, 20)]
        public int level = 2;

        [Tooltip("Wardrobe item given free (fur colour or victory dance only - looks, never stats).")]
        public string cosmeticId = string.Empty;
    }

    /// <summary>
    /// Pet levels 1-20 (P12). XP comes from racing that pet. Rewards are colours and dances
    /// only: a pet's stats never change with its level, so races stay fair.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Pet Levels", fileName = "PetLevels")]
    public sealed class PetLevelTable : ScriptableObject
    {
        public const int MaxLevel = 20;

        [Tooltip("XP needed to go from level 1 to 2.")]
        [SerializeField]
        [Min(1)]
        private int firstLevelXp = 60;

        [Tooltip("Extra XP needed for each further level.")]
        [SerializeField]
        [Min(0)]
        private int extraXpPerLevel = 20;

        [Tooltip("Cosmetic rewards by level (the same for every pet).")]
        [SerializeField]
        private List<LevelReward> rewards = new List<LevelReward>();

        public IReadOnlyList<LevelReward> Rewards => rewards;

        /// <summary>XP needed to go from <paramref name="level"/> to the next.</summary>
        public int XpForNext(int level)
        {
            return firstLevelXp + extraXpPerLevel * Mathf.Max(0, level - 1);
        }

        /// <summary>Level (1-20) for a total XP.</summary>
        public int LevelFor(int totalXp)
        {
            int level = 1;
            int remaining = Mathf.Max(0, totalXp);
            while (level < MaxLevel && remaining >= XpForNext(level))
            {
                remaining -= XpForNext(level);
                level++;
            }

            return level;
        }

        /// <summary>XP gathered towards the next level, and how much that level needs.</summary>
        public void Progress(int totalXp, out int into, out int needed)
        {
            int level = 1;
            int remaining = Mathf.Max(0, totalXp);
            while (level < MaxLevel && remaining >= XpForNext(level))
            {
                remaining -= XpForNext(level);
                level++;
            }

            needed = level >= MaxLevel ? 0 : XpForNext(level);
            into = level >= MaxLevel ? 0 : remaining;
        }

        public void EditorSet(int first, int extra, List<LevelReward> all)
        {
            firstLevelXp = first;
            extraXpPerLevel = extra;
            rewards = all;
        }
    }
}
