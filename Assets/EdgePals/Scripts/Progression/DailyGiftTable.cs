using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>One day's gift: coins, a sticker, or both. Shown before it is opened - never random.</summary>
    [Serializable]
    public sealed class DailyGift
    {
        [Tooltip("Coins in the gift.")]
        [Min(0)]
        public int coins = 20;

        [Tooltip("Sticker in the gift (empty for none; if already owned, the coins are given instead).")]
        public string stickerId = string.Empty;
    }

    /// <summary>
    /// The daily gift (P12): one fixed gift per day, going round this list by date. Missing a
    /// day changes nothing - there is no streak.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Daily Gifts", fileName = "DailyGifts")]
    public sealed class DailyGiftTable : ScriptableObject
    {
        [Tooltip("Gifts in order; day N gets entry N mod count.")]
        [SerializeField]
        private List<DailyGift> gifts = new List<DailyGift>();

        public IReadOnlyList<DailyGift> Gifts => gifts;

        /// <summary>The gift for a day number (days since 2024-01-01).</summary>
        public DailyGift For(int dayNumber)
        {
            if (gifts.Count == 0)
            {
                return null;
            }

            int index = ((dayNumber % gifts.Count) + gifts.Count) % gifts.Count;
            return gifts[index];
        }

        public void EditorSet(List<DailyGift> all)
        {
            gifts = all;
        }
    }
}
