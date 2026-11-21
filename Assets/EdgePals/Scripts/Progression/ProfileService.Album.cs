using EdgePals.Data;
using EdgePals.Utilities;

namespace EdgePals.Progression
{
    /// <summary>P12: the sticker album - collecting, placing and completing pages.</summary>
    public sealed partial class ProfileService
    {
        public bool HasSticker(string stickerId)
        {
            return !string.IsNullOrEmpty(stickerId) && Data.stickerIds.Contains(stickerId);
        }

        /// <summary>Collected but not yet stuck in the album (gets the placing animation once).</summary>
        public bool IsStickerNew(string stickerId)
        {
            return HasSticker(stickerId) && !Data.placedStickerIds.Contains(stickerId);
        }

        public int NewStickerCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Data.stickerIds.Count; i++)
                {
                    count += Data.placedStickerIds.Contains(Data.stickerIds[i]) ? 0 : 1;
                }

                return count;
            }
        }

        /// <summary>The album has shown this sticker's placing animation.</summary>
        public void MarkStickerPlaced(string stickerId)
        {
            if (HasSticker(stickerId) && !Data.placedStickerIds.Contains(stickerId))
            {
                Data.placedStickerIds.Add(stickerId);
                Commit();
            }
        }

        /// <summary>Gives a sticker (and saves). False if it was owned already.</summary>
        public bool AddSticker(string stickerId)
        {
            bool added = AddStickerInternal(stickerId);
            if (added)
            {
                Commit();
            }

            return added;
        }

        /// <summary>Gives a sticker without saving; completes its page if that was the last one.</summary>
        private bool AddStickerInternal(string stickerId)
        {
            if (string.IsNullOrEmpty(stickerId) || Data.stickerIds.Contains(stickerId))
            {
                return false;
            }

            StickerAlbum album = Progression != null ? Progression.Album : null;
            StickerPage page = null;
            if (album != null && album.Find(stickerId, out page) == null)
            {
                GameLog.Warning("Sticker '" + stickerId + "' is not in the album; kept anyway.");
            }

            Data.stickerIds.Add(stickerId);
            if (page != null)
            {
                CheckPage(page);
            }

            return true;
        }

        public int PageStickerCount(string pageId)
        {
            StickerPage page = Progression != null && Progression.Album != null ? Progression.Album.FindPage(pageId) : null;
            if (page == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < page.stickers.Count; i++)
            {
                count += Data.stickerIds.Contains(page.stickers[i].stickerId) ? 1 : 0;
            }

            return count;
        }

        public bool IsPageComplete(string pageId)
        {
            StickerPage page = Progression != null && Progression.Album != null ? Progression.Album.FindPage(pageId) : null;
            return page != null && page.stickers.Count > 0 && PageStickerCount(pageId) >= page.stickers.Count;
        }

        private void CheckPage(StickerPage page)
        {
            if (Data.completedPageIds.Contains(page.pageId) || !IsPageComplete(page.pageId))
            {
                return;
            }

            Data.completedPageIds.Add(page.pageId);
            bool gave = GiveCosmetic(page.rewardCosmeticId);
            GameLog.Info("Sticker page complete: " + page.pageId + (gave ? ", reward " + page.rewardCosmeticId : string.Empty) + ".");
            Celebrate(CelebrationKind.PageComplete, page.pageId, 0, gave ? page.rewardCosmeticId : null);
        }
    }
}
