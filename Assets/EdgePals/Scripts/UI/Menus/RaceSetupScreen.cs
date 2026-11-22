using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Session;
using EdgePals.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Cup select (Grand Prix) or track select (Quick Race), plus the bots' difficulty as three
    /// big icons (one, two, three paws). Each card shows its worlds as icons and what the player
    /// has earned there (cup: trophy; track: best stars). Locked cups show a lock and the cup
    /// to finish first. Go starts the session; the race scene loads.
    /// </summary>
    public sealed class RaceSetupScreen : MenuScreen
    {
        public enum Kind
        {
            Cups = 0,
            Tracks = 1
        }

        private const int MaxWorldIcons = 4;

        private TMP_Text _title;
        private RectTransform _content;
        private HudButton _cardTemplate;
        private readonly List<HudButton> _cards = new List<HudButton>(20);
        private readonly List<Object> _choices = new List<Object>(20);
        private readonly HudButton[] _difficulty = new HudButton[3];
        private HudButton _go;
        private Kind _kind;
        private int _chosen;

        public int ChoiceCount => _choices.Count;

        protected override void OnAttach()
        {
            _title = Part<TMP_Text>("Title");
            _content = Part<RectTransform>("List/Viewport/Content");
            _cardTemplate = Part<HudButton>("List/Viewport/Content/CardTemplate");
            _cardTemplate.gameObject.SetActive(false);
            _difficulty[0] = Button("Difficulty/Easy", () => SetDifficulty(0));
            _difficulty[1] = Button("Difficulty/Normal", () => SetDifficulty(1));
            _difficulty[2] = Button("Difficulty/Hard", () => SetDifficulty(2));
            _go = Button("Go", Go);
            Button("Back", () => Router.Back());
        }

        protected override void OnShow(object argument)
        {
            _kind = argument is Kind kind ? kind : Kind.Tracks;
            _title.text = T(_kind == Kind.Cups ? "menu.choose.cup" : "menu.choose.track");
            BuildCards();
            SetDifficulty((int)Ctx.Profile.Difficulty);
        }

        protected override void OnResume()
        {
            BuildCards();
        }

        // -----------------------------------------------------------------
        // Cards
        // -----------------------------------------------------------------

        private void BuildCards()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                Destroy(_cards[i].gameObject);
            }

            _cards.Clear();
            _choices.Clear();
            int firstOpen = -1;
            if (_kind == Kind.Cups && Ctx.Catalog != null)
            {
                foreach (CupDefinition cup in Ctx.Catalog.Cups)
                {
                    AddCupCard(cup);
                    if (firstOpen < 0 && Ctx.Profile.IsCupUnlocked(cup))
                    {
                        firstOpen = _choices.Count - 1;
                    }
                }
            }
            else if (Ctx.Catalog != null && Ctx.Catalog.Tracks != null)
            {
                foreach (TrackDefinition track in Ctx.Catalog.Tracks.Tracks)
                {
                    if (track != null && !track.IsEndless)
                    {
                        AddTrackCard(track);
                    }
                }

                firstOpen = 0;
            }

            Choose(Mathf.Max(0, firstOpen));
        }

        private HudButton NewCard(Object choice)
        {
            HudButton card = Instantiate(_cardTemplate, _content);
            card.gameObject.SetActive(true);
            int index = _choices.Count;
            card.Clicked += () => Choose(index);
            _cards.Add(card);
            _choices.Add(choice);
            return card;
        }

        private void AddCupCard(CupDefinition cup)
        {
            HudButton card = NewCard(cup);
            Transform t = card.transform;
            t.Find("Art/Title").GetComponent<TMP_Text>().text = Name(cup.NameKey, cup.DisplayName);

            var worlds = new List<Sprite>(3);
            for (int i = 0; i < cup.Rounds.Count; i++)
            {
                worlds.Add(FirstWorldIcon(cup.Rounds[i]));
            }

            SetWorlds(t, worlds);
            int trophy = Ctx.Profile.BestTrophy(cup.CupId);
            Image badge = t.Find("Art/Badge/Icon").GetComponent<Image>();
            TMP_Text badgeText = t.Find("Art/Badge/Text").GetComponent<TMP_Text>();
            badge.sprite = Ctx.Menu.trophy;
            badge.color = trophy >= 0 ? TrophyColour(trophy) : new Color(1f, 1f, 1f, 0.3f);
            badgeText.text = trophy >= 0 ? T("trophy." + (TrophyTier)trophy) : T("menu.notyet");

            bool open = Ctx.Profile.IsCupUnlocked(cup);
            card.Interactable = open;
            t.Find("Art/Badge").gameObject.SetActive(open);
            t.Find("Art/Worlds").gameObject.SetActive(open);
            Transform lockGroup = t.Find("Art/Lock");
            lockGroup.gameObject.SetActive(!open);
            if (!open)
            {
                CupDefinition needed = Ctx.Catalog.FindCup(cup.RequiresCupId);
                string neededName = needed != null ? Name(needed.NameKey, needed.DisplayName) : cup.RequiresCupId;
                lockGroup.Find("Text").GetComponent<TMP_Text>().text = T("menu.cup.locked").Replace("{name}", neededName);
            }
        }

        private void AddTrackCard(TrackDefinition track)
        {
            HudButton card = NewCard(track);
            Transform t = card.transform;
            t.Find("Art/Title").GetComponent<TMP_Text>().text = Name("track." + track.TrackId, track.DisplayName);

            var worlds = new List<Sprite>(4);
            for (int i = 0; i < track.Legs.Count; i++)
            {
                if (track.Legs[i].world != null)
                {
                    worlds.Add(track.Legs[i].world.Icon);
                }
            }

            if (worlds.Count == 0)
            {
                worlds.Add(FirstWorldIcon(track));
            }

            SetWorlds(t, worlds);
            int best = Ctx.Profile.BestStars(track.TrackId);
            Image badge = t.Find("Art/Badge/Icon").GetComponent<Image>();
            badge.sprite = best > 0 ? Ctx.Theme.star : Ctx.Theme.starEmpty;
            badge.color = Color.white;
            t.Find("Art/Badge/Text").GetComponent<TMP_Text>().SetText("{0}", best);
            t.Find("Art/Lock").gameObject.SetActive(false);
        }

        private void SetWorlds(Transform card, List<Sprite> icons)
        {
            for (int i = 0; i < MaxWorldIcons; i++)
            {
                Image image = card.Find("Art/Worlds/W" + i).GetComponent<Image>();
                bool used = i < icons.Count && icons[i] != null;
                image.gameObject.SetActive(used);
                if (used)
                {
                    image.sprite = icons[i];
                }
            }
        }

        private Sprite FirstWorldIcon(TrackDefinition track)
        {
            if (track != null && track.Legs.Count > 0 && track.Legs[0].world != null)
            {
                return track.Legs[0].world.Icon;
            }

            WorldTheme meadow = Ctx.Worlds != null && Ctx.Worlds.Worlds.Count > 0 ? Ctx.Worlds.Worlds[0] : null;
            return meadow != null ? meadow.Icon : Ctx.Theme.flag;
        }

        private string Name(string key, string fallback)
        {
            return Ctx.Strings.Has(key) ? T(key) : fallback;
        }

        private static Color TrophyColour(int tier)
        {
            switch ((TrophyTier)tier)
            {
                case TrophyTier.Gold: return new Color(1f, 0.8f, 0.22f);
                case TrophyTier.Silver: return new Color(0.8f, 0.84f, 0.9f);
                case TrophyTier.Bronze: return new Color(0.86f, 0.56f, 0.32f);
                default: return new Color(0.45f, 0.86f, 0.7f);
            }
        }

        /// <summary>Selects a card (cup or track). Locked cards cannot be chosen.</summary>
        public void Choose(int index)
        {
            if (index < 0 || index >= _cards.Count || !_cards[index].Interactable)
            {
                return;
            }

            _chosen = index;
            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].transform.Find("Art/Selected").gameObject.SetActive(i == _chosen);
            }

            _go.Interactable = true;
        }

        // -----------------------------------------------------------------
        // Difficulty and go
        // -----------------------------------------------------------------

        public void SetDifficulty(int level)
        {
            level = Mathf.Clamp(level, 0, 2);
            Ctx.Profile.Difficulty = (AiSkillTier)level;
            for (int i = 0; i < _difficulty.Length; i++)
            {
                if (_difficulty[i] != null)
                {
                    _difficulty[i].transform.Find("Art/Selected").gameObject.SetActive(i == level);
                }
            }
        }

        /// <summary>Starts the chosen cup or track with the chosen pet and difficulty.</summary>
        public void Go()
        {
            if (_chosen < 0 || _chosen >= _choices.Count)
            {
                return;
            }

            PetDefinition pet = Ctx.Profile.SelectedPet;
            string petId = pet != null ? pet.PetId : null;
            AiSkillTier difficulty = Ctx.Profile.Difficulty;
            if (_choices[_chosen] is CupDefinition cup)
            {
                Ctx.Sessions.StartCup(cup, petId, difficulty);
            }
            else if (_choices[_chosen] is TrackDefinition track)
            {
                Ctx.Sessions.StartSingleRace(track, petId, difficulty);
            }
        }
    }
}
