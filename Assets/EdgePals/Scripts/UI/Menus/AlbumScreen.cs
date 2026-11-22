using System.Collections.Generic;
using EdgePals.Cosmetics;
using EdgePals.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The sticker album (P12): page tabs down the left, the page's stickers in a grid, how
    /// many are collected and the wardrobe item the page gives when complete. Empty spots show
    /// where the sticker comes from (golden paw, mission, trophy, letters, gift). New stickers
    /// are stuck in with a little bounce-and-wobble, once, the first time the page is opened.
    /// </summary>
    public sealed class AlbumScreen : MenuScreen
    {
        private const int Tabs = 8;
        private const int Slots = 12;
        private const float PlaceSeconds = 0.45f;
        private const float PlaceGap = 0.18f;

        private readonly HudButton[] _tabs = new HudButton[Tabs];
        private readonly Transform[] _slots = new Transform[Slots];
        private readonly List<int> _placing = new List<int>(Slots);
        private int _page;
        private float _placeTimer;

        protected override void OnAttach()
        {
            for (int i = 0; i < Tabs; i++)
            {
                int index = i;
                _tabs[i] = Button("Tabs/Tab" + i, () => ShowPage(index));
            }

            for (int i = 0; i < Slots; i++)
            {
                _slots[i] = transform.Find("Page/Slots/S" + i);
            }

            Button("Back", () => Router.Back());
        }

        protected override void OnShow(object argument)
        {
            ShowPage(FirstPageWithNewStickers());
        }

        protected override void OnResume()
        {
            ShowPage(_page);
        }

        private StickerAlbum Album => Ctx.Profile.Progression != null ? Ctx.Profile.Progression.Album : null;

        private int FirstPageWithNewStickers()
        {
            StickerAlbum album = Album;
            if (album == null)
            {
                return 0;
            }

            for (int p = 0; p < album.Pages.Count; p++)
            {
                foreach (StickerDefinition sticker in album.Pages[p].stickers)
                {
                    if (Ctx.Profile.IsStickerNew(sticker.stickerId))
                    {
                        return p;
                    }
                }
            }

            return 0;
        }

        public void ShowPage(int index)
        {
            StickerAlbum album = Album;
            int pages = album != null ? album.Pages.Count : 0;
            _page = Mathf.Clamp(index, 0, Mathf.Max(0, pages - 1));
            for (int i = 0; i < Tabs; i++)
            {
                if (_tabs[i] == null)
                {
                    continue;
                }

                bool used = i < pages;
                _tabs[i].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                StickerPage tabPage = album.Pages[i];
                Image icon = _tabs[i].transform.Find("Art/Icon")?.GetComponent<Image>();
                if (icon != null && tabPage.icon != null)
                {
                    icon.sprite = tabPage.icon;
                }

                _tabs[i].transform.Find("Art/Selected")?.gameObject.SetActive(i == _page);
                _tabs[i].transform.Find("Art/New")?.gameObject.SetActive(PageHasNew(tabPage));
            }

            if (album == null || pages == 0)
            {
                return;
            }

            StickerPage page = album.Pages[_page];
            SetText("Page/Title", T(page.nameKey));
            int have = Ctx.Profile.PageStickerCount(page.pageId);
            Transform count = transform.Find("Page/Count");
            if (count != null)
            {
                count.GetComponent<TMP_Text>().SetText("{0}/{1}", have, page.stickers.Count);
            }

            ShowReward(page, have >= page.stickers.Count && page.stickers.Count > 0);
            _placing.Clear();
            for (int i = 0; i < Slots; i++)
            {
                Transform slot = _slots[i];
                if (slot == null)
                {
                    continue;
                }

                bool used = i < page.stickers.Count;
                slot.gameObject.SetActive(used);
                if (used)
                {
                    FillSlot(slot, page.stickers[i]);
                    if (Ctx.Profile.IsStickerNew(page.stickers[i].stickerId))
                    {
                        _placing.Add(i);
                    }
                }
            }

            _placeTimer = 0f;
        }

        private bool PageHasNew(StickerPage page)
        {
            foreach (StickerDefinition sticker in page.stickers)
            {
                if (Ctx.Profile.IsStickerNew(sticker.stickerId))
                {
                    return true;
                }
            }

            return false;
        }

        private void FillSlot(Transform slot, StickerDefinition sticker)
        {
            bool have = Ctx.Profile.HasSticker(sticker.stickerId);
            Transform got = slot.Find("Sticker");
            Transform missing = slot.Find("Missing");
            got.gameObject.SetActive(have);
            missing.gameObject.SetActive(!have);
            got.localScale = Vector3.one;
            got.localRotation = Quaternion.identity;
            if (have)
            {
                got.Find("Disc").GetComponent<Image>().color = sticker.tint;
                Image icon = got.Find("Icon").GetComponent<Image>();
                icon.sprite = sticker.icon != null ? sticker.icon : Ctx.Menu.sticker;
            }
            else
            {
                missing.Find("Hint").GetComponent<Image>().sprite = HintFor(sticker.source);
            }
        }

        private Sprite HintFor(StickerSource source)
        {
            switch (source)
            {
                case StickerSource.GoldenPaw: return Ctx.Menu.goldenPaw != null ? Ctx.Menu.goldenPaw : Ctx.Theme.coin;
                case StickerSource.Mission: return Ctx.Menu.check;
                case StickerSource.Trophy: return Ctx.Menu.trophy;
                case StickerSource.LetterHunt: return Ctx.Theme.star;
                default: return Ctx.Menu.gift != null ? Ctx.Menu.gift : Ctx.Theme.coin;
            }
        }

        private void ShowReward(StickerPage page, bool complete)
        {
            Transform reward = transform.Find("Page/Reward");
            if (reward == null)
            {
                return;
            }

            CosmeticItemDefinition item = Ctx.Cosmetics != null && Ctx.Cosmetics.Catalog != null ? Ctx.Cosmetics.Catalog.Find(page.rewardCosmeticId) : null;
            reward.gameObject.SetActive(item != null);
            if (item == null)
            {
                return;
            }

            reward.Find("Icon").GetComponent<Image>().sprite = item.Icon;
            reward.Find("Text").GetComponent<TMP_Text>().text = complete ? T("prog.page.done") : T("prog.page.reward");
            reward.Find("Tick").gameObject.SetActive(complete);
        }

        private void SetText(string path, string text)
        {
            Transform part = transform.Find(path);
            if (part != null)
            {
                part.GetComponent<TMP_Text>().text = text;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (_placing.Count == 0)
            {
                return;
            }

            // New stickers are stuck in one after another: drop from big, bounce, wobble.
            _placeTimer += Time.unscaledDeltaTime;
            StickerAlbum album = Album;
            for (int n = 0; n < _placing.Count; n++)
            {
                Transform got = _slots[_placing[n]].Find("Sticker");
                float previous = Mathf.Clamp01((_placeTimer - Time.unscaledDeltaTime - n * PlaceGap) / PlaceSeconds);
                float t = Mathf.Clamp01((_placeTimer - n * PlaceGap) / PlaceSeconds);
                if (previous < 0.5f && t >= 0.5f)
                {
                    // The moment it lands.
                    EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.StickerPlace);
                }

                float scale = Mathf.LerpUnclamped(1.8f, 1f, UiTween.EaseOutBack(t));
                got.localScale = new Vector3(scale, scale, 1f);
                got.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 3f) * 12f * (1f - t));
            }

            if (_placeTimer >= (_placing.Count - 1) * PlaceGap + PlaceSeconds && album != null)
            {
                StickerPage page = album.Pages[_page];
                for (int n = 0; n < _placing.Count; n++)
                {
                    Ctx.Profile.MarkStickerPlaced(page.stickers[_placing[n]].stickerId);
                }

                _placing.Clear();
                Transform tab = _tabs[_page] != null ? _tabs[_page].transform.Find("Art/New") : null;
                if (tab != null)
                {
                    tab.gameObject.SetActive(false);
                }
            }
        }
    }
}
