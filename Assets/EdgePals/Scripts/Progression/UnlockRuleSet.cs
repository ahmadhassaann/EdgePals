using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>What an unlock rule opens.</summary>
    public enum UnlockTarget
    {
        Pet = 0,
        Cup = 1
    }

    /// <summary>What has to happen first.</summary>
    public enum UnlockCondition
    {
        /// <summary>Open from the start.</summary>
        Free = 0,

        /// <summary>Finish the cup <see cref="UnlockRule.conditionId"/> (any trophy).</summary>
        FinishCup = 1,

        /// <summary>Earn at least <see cref="UnlockRule.amount"/> stars in total.</summary>
        TotalStars = 2,

        /// <summary>Any pet reaches level <see cref="UnlockRule.amount"/>.</summary>
        PetLevel = 3,

        /// <summary>Complete the sticker page <see cref="UnlockRule.conditionId"/>.</summary>
        StickerPage = 4,

        /// <summary>Finish <see cref="UnlockRule.amount"/> races (any mode).</summary>
        RacesFinished = 5
    }

    /// <summary>One "do this to open that" rule (P12).</summary>
    [Serializable]
    public sealed class UnlockRule
    {
        [Tooltip("Pet or cup.")]
        public UnlockTarget target;

        [Tooltip("Pet id or cup id this rule opens.")]
        public string targetId = string.Empty;

        [Tooltip("What the child has to do.")]
        public UnlockCondition condition;

        [Tooltip("Cup id (FinishCup) or sticker page id (StickerPage).")]
        public string conditionId = string.Empty;

        [Tooltip("Stars, pet level or races, depending on the condition.")]
        [Min(0)]
        public int amount;
    }

    /// <summary>
    /// Every unlock in the game as data (P12): pets and cups. Tunable without code. A pet or
    /// cup with no rule here falls back to its own settings (pet unlock rule, cup "requires").
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Unlock Rules", fileName = "UnlockRules")]
    public sealed class UnlockRuleSet : ScriptableObject
    {
        [Tooltip("One rule per pet or cup.")]
        [SerializeField]
        private List<UnlockRule> rules = new List<UnlockRule>();

        public IReadOnlyList<UnlockRule> Rules => rules;

        public UnlockRule Find(UnlockTarget target, string id)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i] != null && rules[i].target == target && rules[i].targetId == id)
                {
                    return rules[i];
                }
            }

            return null;
        }

        public void EditorSet(List<UnlockRule> all)
        {
            rules = all;
        }
    }
}
