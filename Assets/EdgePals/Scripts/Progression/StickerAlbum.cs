using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>Where a sticker comes from (shown as a hint on its empty spot).</summary>
    public enum StickerSource
    {
        GoldenPaw = 0,
        Mission = 1,
        Trophy = 2,
        LetterHunt = 3,
        DailyGift = 4
    }

    /// <summary>One sticker.</summary>
    [Serializable]
    public sealed class StickerDefinition
    {
        [Tooltip("Stable id (saved). Golden paws: 'paw.<trackId>.<index>'.")]
        public string stickerId = string.Empty;

        [Tooltip("How to get it.")]
        public StickerSource source;

        [Tooltip("Picture on the sticker.")]
        public Sprite icon;

        [Tooltip("Background colour of the sticker.")]
        public Color tint = Color.white;
    }

    /// <summary>One album page. Completing it gives a wardrobe item.</summary>
    [Serializable]
    public sealed class StickerPage
    {
        [Tooltip("Stable id (saved).")]
        public string pageId = string.Empty;

        [Tooltip("Localization key of the page title.")]
        public string nameKey = string.Empty;

        [Tooltip("Tab icon.")]
        public Sprite icon;

        [Tooltip("Page colour.")]
        public Color tint = Color.white;

        [Tooltip("Wardrobe item given free when every sticker on the page is collected (empty for none).")]
        public string rewardCosmeticId = string.Empty;

        [Tooltip("The stickers on the page, in order.")]
        public List<StickerDefinition> stickers = new List<StickerDefinition>();
    }

    /// <summary>
    /// The sticker album (P12): a page per world (golden paws found in that world's tracks,
    /// mission stickers) and special pages (cup trophies, the weekly letter hunt).
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Sticker Album", fileName = "StickerAlbum")]
    public sealed class StickerAlbum : ScriptableObject
    {
        [Tooltip("Album pages, in order.")]
        [SerializeField]
        private List<StickerPage> pages = new List<StickerPage>();

        public IReadOnlyList<StickerPage> Pages => pages;

        public StickerDefinition Find(string stickerId)
        {
            return Find(stickerId, out _);
        }

        public StickerDefinition Find(string stickerId, out StickerPage page)
        {
            page = null;
            if (string.IsNullOrEmpty(stickerId))
            {
                return null;
            }

            for (int p = 0; p < pages.Count; p++)
            {
                List<StickerDefinition> stickers = pages[p].stickers;
                for (int s = 0; s < stickers.Count; s++)
                {
                    if (stickers[s].stickerId == stickerId)
                    {
                        page = pages[p];
                        return stickers[s];
                    }
                }
            }

            return null;
        }

        public StickerPage FindPage(string pageId)
        {
            for (int p = 0; p < pages.Count; p++)
            {
                if (pages[p].pageId == pageId)
                {
                    return pages[p];
                }
            }

            return null;
        }

        public int StickerCount
        {
            get
            {
                int count = 0;
                for (int p = 0; p < pages.Count; p++)
                {
                    count += pages[p].stickers.Count;
                }

                return count;
            }
        }

        /// <summary>The golden-paw sticker id for a track's paw.</summary>
        public static string PawStickerId(string trackId, int index)
        {
            return "paw." + trackId + "." + index;
        }

        public void EditorSet(List<StickerPage> all)
        {
            pages = all;
        }
    }
}
