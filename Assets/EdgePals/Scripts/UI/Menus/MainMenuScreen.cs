using UnityEngine;
using EdgePals.Data;

namespace EdgePals.UI
{
    /// <summary>What the player is setting up when they go through pet select.</summary>
    public enum RaceIntent
    {
        GrandPrix = 0,
        QuickRace = 1,
        Endless = 2
    }

    /// <summary>
    /// Home (P10): the chosen pet idles on its podium behind big icon buttons - Play (Grand
    /// Prix), Quick Race, Endless, Friends, Wardrobe, Stickers, Trophies, Settings - with the
    /// coin and star counters top-right. Friends is online multiplayer (P11), only once a
    /// parent has switched online play on. P12: the "Today" panel (daily missions, Paw
    /// Level, letters, daily gift); Stickers opens the album, Trophies the trophy shelf.
    /// </summary>
    public sealed class MainMenuScreen : MenuScreen
    {
        private MissionPanel _missions;
        private GameObject _stickerBadge;

        protected override void OnAttach()
        {
            _missions = transform.Find("Missions")?.GetComponent<MissionPanel>();
            if (_missions != null)
            {
                _missions.Bind(Ctx, Router);
            }

            _stickerBadge = transform.Find("Buttons/Stickers/Art/New")?.gameObject;
            Button("Buttons/Play", Play);
            Button("Buttons/QuickRace", QuickRace);
            Button("Buttons/Endless", Endless);
            Button("Buttons/Friends", Friends);
            Button("Buttons/Wardrobe", Wardrobe);
            Button("Buttons/Stickers", Stickers);
            Button("Buttons/Trophies", Trophies);
            Button("Buttons/Settings", Settings);
            if (!EdgePals.Core.ReleaseFeatures.OnlinePlay)
            {
                HideFriends();
            }
        }

        /// <summary>
        /// P17: the children's release has no online play. Friends is hidden and the buttons
        /// after it in the bottom row each take the place of the one before, so no gap is left.
        /// </summary>
        private void HideFriends()
        {
            string[] row = { "Buttons/Friends", "Buttons/Wardrobe", "Buttons/Stickers", "Buttons/Trophies" };
            var slots = new Vector2[row.Length];
            var items = new RectTransform[row.Length];
            for (int i = 0; i < row.Length; i++)
            {
                items[i] = transform.Find(row[i]) as RectTransform;
                if (items[i] == null)
                {
                    return;
                }

                slots[i] = items[i].anchoredPosition;
            }

            items[0].gameObject.SetActive(false);
            for (int i = 1; i < row.Length; i++)
            {
                items[i].anchoredPosition = slots[i - 1];
            }
        }

        protected override void OnShow(object argument)
        {
            ShowPet();
            RefreshProgress();
        }

        protected override void OnResume()
        {
            ShowPet();
            RefreshProgress();
        }

        private void RefreshProgress()
        {
            if (_missions != null)
            {
                _missions.Refresh();
            }

            if (_stickerBadge != null)
            {
                _stickerBadge.SetActive(Ctx.Profile.NewStickerCount > 0);
            }
        }

        private void ShowPet()
        {
            PetDefinition pet = Ctx.Profile.SelectedPet;
            if (Ctx.Stage != null && pet != null)
            {
                Ctx.Stage.ShowHome(pet.PetId);
            }
        }

        public void Play()
        {
            Router.Push("petselect", RaceIntent.GrandPrix);
        }

        public void QuickRace()
        {
            Router.Push("petselect", RaceIntent.QuickRace);
        }

        public void Endless()
        {
            Router.Push("petselect", RaceIntent.Endless);
        }

        public void Wardrobe()
        {
            Router.Push("wardrobe");
        }

        public void Settings()
        {
            Router.Push("settings");
        }

        public void Friends()
        {
            if (!EdgePals.Core.ReleaseFeatures.OnlinePlay)
            {
                return;
            }

            if (!Ctx.Profile.OnlineAllowed)
            {
                // Online play is off until a parent switches it on in the parent area.
                Router.Push("message", new MessageRequest(T("net.parent.needed"), Ctx.Menu.parent));
                return;
            }

            Router.Push("online");
        }

        public void Stickers()
        {
            Router.Push("album");
        }

        public void Trophies()
        {
            Router.Push("trophies");
        }
    }
}
