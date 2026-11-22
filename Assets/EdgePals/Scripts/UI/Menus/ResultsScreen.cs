using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.Session;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The Results scene (P10): the pets on the podium, the places, the score breakdown
    /// (distance, coins, stars, style, best combo, score) and the coins flying into the counter;
    /// then Next Round (cup), Race Again, or Menu. When a cup ends, a second page shows the cup
    /// standings and the trophy. Rewards are already banked by the race; this only shows them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ResultsScreen : MonoBehaviour
    {
        [SerializeField] private HudTheme theme;
        [SerializeField] private MenuTheme menuTheme;
        [SerializeField] private PodiumStage podium;
        [SerializeField] private CurrencyBar currency;
        [SerializeField] private PetCatalog pets;
        [SerializeField] private LocalizationSet strings;

        [Tooltip("Pooled coins that fly into the counter.")]
        [SerializeField]
        private RectTransform[] flyers = new RectTransform[0];

        private SessionService _sessions;
        private RaceSession _session;
        private RaceResults _results;
        private LocalizationService _strings;
        private GameObject _racePage;
        private GameObject _cupPage;
        private RectTransform _coinOrigin;
        private int _pendingFlights;
        private int _coinsPerFlight;
        private int _coinsLeft;
        private float _nextFlight;
        private readonly List<Flight> _flights = new List<Flight>(10);

        private struct Flight
        {
            public RectTransform Rect;
            public UiPulse Time;
            public Vector3 From;
            public int Coins;
        }

        public RaceResults Results => _results;

        public bool CupPageShowing => _cupPage != null && _cupPage.activeSelf;

        public void EditorSetup(HudTheme hud, MenuTheme menu, PodiumStage stage, CurrencyBar bar, PetCatalog petCatalog,
            LocalizationSet localization, RectTransform[] coinFlyers)
        {
            theme = hud;
            menuTheme = menu;
            podium = stage;
            currency = bar;
            pets = petCatalog;
            strings = localization;
            flyers = coinFlyers;
        }

        private void Awake()
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            _strings = LocalizationService.Ensure(strings);
            ProfileService.Ensure(pets);
            CosmeticsService.Ensure();
            _sessions = SessionService.Ensure();
            EdgePals.Audio.AudioService.Ensure(_sessions.Catalog != null ? _sessions.Catalog.Audio : null);
            _session = _sessions.Current;
            _results = _session != null && _session.RoundResults.Count > 0 ? _session.RoundResults[_session.RoundResults.Count - 1] : null;
            _racePage = transform.Find("Race").gameObject;
            _cupPage = transform.Find("Cup").gameObject;
            _coinOrigin = (RectTransform)transform.Find("Race/Breakdown/Coins/Icon");

            Wire("Race/Buttons/Next", NextRound);
            Wire("Race/Buttons/Again", RaceAgain);
            Wire("Race/Buttons/Menu", GoToMenu);
            Wire("Race/Buttons/Cup", ShowCupPage);
            Wire("Cup/Buttons/Again", RaceAgain);
            Wire("Cup/Buttons/Menu", GoToMenu);
            for (int i = 0; i < flyers.Length; i++)
            {
                flyers[i].gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            _cupPage.SetActive(false);
            _racePage.SetActive(true);
            ShowRacePage();
        }

        private void Wire(string path, System.Action action)
        {
            var button = transform.Find(path).GetComponent<HudButton>();
            button.Clicked += action;
        }

        private string T(string key) => _strings.Get(key);

        // -----------------------------------------------------------------
        // Race page
        // -----------------------------------------------------------------

        private void ShowRacePage()
        {
            bool cup = _session != null && _session.Mode == GameModeType.Cup;
            bool endless = _results != null && _results.IsEndless;
            SetText("Race/Title", _results == null ? T("menu.results")
                : cup ? T("hud.round").Replace("{0}", (_session.RoundResults.Count).ToString()).Replace("{1}", _session.RoundCount.ToString())
                : endless ? T("menu.endless") : T("menu.results"));

            Active("Race/Buttons/Next", cup && !_session.IsComplete);
            Active("Race/Buttons/Cup", cup && _session.IsComplete);
            Active("Race/Buttons/Again", !cup && _session != null);
            ApplyOnline(cup);
            if (_results == null)
            {
                Active("Race/Placings", false);
                Active("Race/Breakdown", false);
                return;
            }

            FillPlacings(cup, endless);
            FillBreakdown();

            // P12: what the race earned (banked already): coins with bonuses, stars, pet XP.
            ProfileService profile = ProfileService.Ensure();
            RaceReward reward = profile.LastReward;
            bool hasReward = reward.TotalCoins > 0 || reward.Xp > 0;
            FillRewards(profile, reward, endless, hasReward);
            if (hasReward)
            {
                StartCoins(reward.TotalCoins - reward.TrophyCoins, reward.TrophyCoins);
            }
            else
            {
                StartCoins(_results.PawCoins, cup && _session.IsComplete ? RaceSession.TrophyCoinBonus[(int)_session.PlayerTrophy] : 0);
            }
        }

        private void FillPlacings(bool cup, bool endless)
        {
            IReadOnlyList<RacerResult> placings = _results.Placings;
            for (int i = 0; i < 4; i++)
            {
                Transform row = transform.Find("Race/Placings/Row" + i);
                bool used = i < placings.Count;
                row.gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                RacerResult r = placings[i];
                PetDefinition pet = pets != null ? pets.Find(r.PetId) : null;
                row.Find("Medal").GetComponent<Image>().sprite = theme.MedalFor(r.Position);
                row.Find("Medal").GetComponent<Image>().color = theme.PlaceColor(r.Position);
                row.Find("Place").GetComponent<TMP_Text>().SetText("{0}", r.Position);
                row.Find("Head").GetComponent<Image>().sprite = pet != null && pet.Icon != null ? pet.Icon : theme.fallbackHead;
                row.Find("Name").GetComponent<TMP_Text>().text = r.IsPlayer ? T("menu.you") : pet != null ? T(pet.NameKey) : r.DisplayName;
                TMP_Text value = row.Find("Value").GetComponent<TMP_Text>();
                if (cup)
                {
                    value.SetText("+{0}", r.RoundPoints);
                }
                else if (endless)
                {
                    value.SetText("{0} m", Mathf.Floor(r.DistanceTravelled));
                }
                else
                {
                    value.SetText(r.Finished ? "{0:1}s" : "-", r.FinishTime);
                }

                row.GetComponent<Image>().color = r.IsPlayer ? theme.coinColor : theme.panelColor;
                if (podium != null)
                {
                    podium.Place(pet, r.Position, r.IsPlayer);
                }
            }
        }

        private void FillBreakdown()
        {
            RacerResult you = _results.PlayerResult;
            SetNumber("Race/Breakdown/Distance/Value", "{0} m", Mathf.Floor(you.DistanceTravelled));
            SetNumber("Race/Breakdown/Coins/Value", "{0}", _results.PawCoins);
            if (_results.TotalStars > 0)
            {
                transform.Find("Race/Breakdown/Stars/Value").GetComponent<TMP_Text>().SetText("{0}/{1}", _results.Stars, _results.TotalStars);
            }
            else
            {
                SetNumber("Race/Breakdown/Stars/Value", "{0}", _results.Stars);
            }

            SetNumber("Race/Breakdown/Style/Value", "{0}", you.Stats.CleanPasses + you.Stats.PerfectActions + you.Stats.NearMisses);
            SetNumber("Race/Breakdown/Combo/Value", "x{0}", Mathf.Max(1, you.Stats.BestCombo));
            SetNumber("Race/Breakdown/Score/Value", "{0}", you.Stats.Score);
        }

        /// <summary>
        /// P12 reward panel: total coins (collected + place + score), the race's stars (finish,
        /// all stars, top 2) as filled or empty stars, the pet's level and XP bar (with a
        /// "Level up!" badge), and "New best!" after an Endless personal best.
        /// </summary>
        private void FillRewards(ProfileService profile, RaceReward reward, bool endless, bool hasReward)
        {
            Transform panel = transform.Find("Race/Rewards");
            if (panel == null)
            {
                return;
            }

            panel.gameObject.SetActive(hasReward);
            if (!hasReward)
            {
                return;
            }

            panel.Find("Coins/Value").GetComponent<TMP_Text>().SetText("+{0}", reward.TotalCoins);
            panel.Find("Coins/Detail").GetComponent<TMP_Text>().text = T("prog.reward.detail")
                .Replace("{place}", reward.PlaceCoins.ToString()).Replace("{score}", reward.ScoreCoins.ToString());
            Transform stars = panel.Find("Stars");
            stars.gameObject.SetActive(!endless);
            bool[] earned = { reward.StarFinish, reward.StarAllStars, reward.StarTopTwo };
            for (int i = 0; i < 3; i++)
            {
                Image star = stars.Find("S" + i).GetComponent<Image>();
                star.sprite = earned[i] ? theme.star : theme.starEmpty;
            }

            panel.Find("Best").gameObject.SetActive(endless && profile.LastRaceNewBest);

            PetDefinition pet = pets != null ? pets.Find(profile.LastXpPetId) : null;
            Transform level = panel.Find("Level");
            level.gameObject.SetActive(pet != null);
            if (pet == null)
            {
                return;
            }

            level.Find("Head").GetComponent<Image>().sprite = pet.Icon != null ? pet.Icon : theme.fallbackHead;
            level.Find("Text").GetComponent<TMP_Text>().text = T("prog.level").Replace("{level}", profile.LastLevelAfter.ToString())
                .Replace("{xp}", reward.Xp.ToString());
            int into = 0;
            int needed = 0;
            PetLevelTable levels = profile.Progression != null ? profile.Progression.PetLevels : null;
            if (levels != null)
            {
                levels.Progress(profile.PetXp(profile.LastXpPetId), out into, out needed);
            }

            level.Find("Bar/Fill").GetComponent<Image>().fillAmount = needed > 0 ? into / (float)needed : 1f;
            level.Find("Up").gameObject.SetActive(profile.LastLevelAfter > profile.LastLevelBefore);
        }

        // -----------------------------------------------------------------
        // Cup page
        // -----------------------------------------------------------------

        public void ShowCupPage()
        {
            if (_session == null || _session.Cup == null)
            {
                return;
            }

            _racePage.SetActive(false);
            _cupPage.SetActive(true);
            SetText("Cup/Title", _strings.Has(_session.Cup.NameKey) ? T(_session.Cup.NameKey) : _session.Cup.DisplayName);
            TrophyTier trophy = _session.PlayerTrophy;
            Image icon = transform.Find("Cup/Trophy/Icon").GetComponent<Image>();
            icon.sprite = menuTheme.trophy;
            icon.color = trophy == TrophyTier.Gold ? theme.placeColors[0] : trophy == TrophyTier.Silver ? theme.placeColors[1]
                : trophy == TrophyTier.Bronze ? theme.placeColors[2] : theme.mint;
            SetText("Cup/Trophy/Text", T("trophy." + trophy));

            IReadOnlyList<CupEntry> ranked = _session.Standings.Ranked;
            for (int i = 0; i < 4; i++)
            {
                Transform row = transform.Find("Cup/Standings/Row" + i);
                bool used = i < ranked.Count;
                row.gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                CupEntry entry = ranked[i];
                string petId = PetIdOf(entry.RacerId);
                PetDefinition pet = pets != null ? pets.Find(petId) : null;
                row.Find("Medal").GetComponent<Image>().sprite = theme.MedalFor(i + 1);
                row.Find("Medal").GetComponent<Image>().color = theme.PlaceColor(i + 1);
                row.Find("Place").GetComponent<TMP_Text>().SetText("{0}", i + 1);
                row.Find("Head").GetComponent<Image>().sprite = pet != null && pet.Icon != null ? pet.Icon : theme.fallbackHead;
                row.Find("Name").GetComponent<TMP_Text>().text = entry.IsPlayer ? T("menu.you") : pet != null ? T(pet.NameKey) : entry.DisplayName;
                row.Find("Value").GetComponent<TMP_Text>().SetText("{0}", entry.Points);
                row.GetComponent<Image>().color = entry.IsPlayer ? theme.coinColor : theme.panelColor;
            }
        }

        private string PetIdOf(int racerId)
        {
            for (int r = _session.RoundResults.Count - 1; r >= 0; r--)
            {
                IReadOnlyList<RacerResult> placings = _session.RoundResults[r].Placings;
                for (int i = 0; i < placings.Count; i++)
                {
                    if (placings[i].RacerId == racerId)
                    {
                        return placings[i].PetId;
                    }
                }
            }

            return string.Empty;
        }

        // -----------------------------------------------------------------
        // Buttons
        // -----------------------------------------------------------------

        public void NextRound()
        {
            if (_session != null && _session.IsOnline)
            {
                // Online the host moves everyone on together.
                OnlineFlow()?.HostNextRound();
                return;
            }

            _sessions.Continue();
        }

        public void RaceAgain()
        {
            if (_session != null && _session.IsOnline)
            {
                OnlineFlow()?.HostBackToRoom();
                return;
            }

            _sessions.StartAgain();
        }

        public void GoToMenu()
        {
            IOnlineFlow flow = _session != null && _session.IsOnline ? OnlineFlow() : null;
            if (flow != null && flow.IsConnected)
            {
                flow.LeaveRoom();
                return;
            }

            if (_session != null)
            {
                _sessions.EndSession();
            }
            else if (ServiceLocator.TryGet(out ISceneLoadService loader) && loader.LoadScene(SceneId.MainMenu))
            {
                return;
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(SceneCatalog.MainMenu);
            }
        }

        // -----------------------------------------------------------------
        // Coins flying into the counter
        // -----------------------------------------------------------------

        private void StartCoins(int raceCoins, int bonus)
        {
            int earned = raceCoins + bonus;
            if (currency == null)
            {
                return;
            }

            ProfileService profile = ProfileService.Ensure(pets);
            currency.Hold(Mathf.Max(0, profile.Coins - earned));
            if (earned <= 0 || flyers.Length == 0)
            {
                currency.Release();
                return;
            }

            _pendingFlights = Mathf.Clamp(earned / 10, 1, 12);
            _coinsPerFlight = Mathf.Max(1, earned / _pendingFlights);
            _coinsLeft = earned;
            _nextFlight = 0.6f;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                GoToMenu();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (_pendingFlights > 0)
            {
                _nextFlight -= dt;
                if (_nextFlight <= 0f)
                {
                    _nextFlight = 0.09f;
                    _pendingFlights--;
                    int coins = _pendingFlights == 0 ? _coinsLeft : _coinsPerFlight;
                    _coinsLeft -= coins;
                    Launch(coins);
                }
            }

            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                Flight flight = _flights[i];
                flight.Time.Tick(dt);
                float t = UiTween.EaseInOutSine(flight.Time.Progress);
                Vector3 to = currency.CoinIcon != null ? currency.CoinIcon.position : flight.From;
                Vector3 control = (flight.From + to) * 0.5f + Vector3.up * 120f;
                flight.Rect.position = Vector3.Lerp(Vector3.Lerp(flight.From, control, t), Vector3.Lerp(control, to, t), t);
                _flights[i] = flight;
                if (!flight.Time.Running)
                {
                    flight.Rect.gameObject.SetActive(false);
                    currency.CountUp(flight.Coins);
                    _flights.RemoveAt(i);
                    if (_pendingFlights == 0 && _flights.Count == 0)
                    {
                        currency.Release();
                    }
                }
            }
        }

        private void Launch(int coins)
        {
            RectTransform flyer = null;
            for (int i = 0; i < flyers.Length; i++)
            {
                if (!flyers[i].gameObject.activeSelf)
                {
                    flyer = flyers[i];
                    break;
                }
            }

            if (flyer == null)
            {
                currency.CountUp(coins);
                return;
            }

            flyer.gameObject.SetActive(true);
            var flight = new Flight { Rect = flyer, From = _coinOrigin != null ? _coinOrigin.position : flyer.position, Coins = coins };
            flight.Time.Start(0.6f);
            flyer.position = flight.From;
            _flights.Add(flight);
        }

        // -----------------------------------------------------------------
        // Online rooms (P11)
        // -----------------------------------------------------------------

        private static IOnlineFlow OnlineFlow()
        {
            return ServiceLocator.TryGet(out IOnlineFlow flow) ? flow : null;
        }

        /// <summary>
        /// Online, only the host moves the room on (Next Round, or Back to the room); everyone
        /// else sees "Waiting for the host". If the host has gone, the race was ended kindly
        /// and Menu is the way out.
        /// </summary>
        private void ApplyOnline(bool cup)
        {
            bool online = _session != null && _session.IsOnline;
            if (!online)
            {
                ActiveIfPresent("Race/Buttons/Waiting", false);
                ActiveIfPresent("Cup/Buttons/Waiting", false);
                return;
            }

            IOnlineFlow flow = OnlineFlow();
            bool connected = flow != null && flow.IsConnected;
            bool host = connected && flow.IsHost;
            bool cupDone = cup && _session.IsComplete;
            Active("Race/Buttons/Next", host && cup && !cupDone);
            Active("Race/Buttons/Again", host && !cup);
            Active("Cup/Buttons/Again", host);
            string room = T("net.backtoroom");
            SetText("Race/Buttons/Again/Label", room);
            SetText("Cup/Buttons/Again/Label", room);

            string wait = connected ? T("net.waiting") : T("net.hostleft");
            ActiveIfPresent("Race/Buttons/Waiting", !host && !cupDone);
            ActiveIfPresent("Cup/Buttons/Waiting", !host);
            Transform raceWait = transform.Find("Race/Buttons/Waiting/Text");
            Transform cupWait = transform.Find("Cup/Buttons/Waiting/Text");
            if (raceWait != null)
            {
                raceWait.GetComponent<TMP_Text>().text = wait;
            }

            if (cupWait != null)
            {
                cupWait.GetComponent<TMP_Text>().text = wait;
            }
        }

        private void ActiveIfPresent(string path, bool active)
        {
            Transform part = transform.Find(path);
            if (part != null)
            {
                part.gameObject.SetActive(active);
            }
        }

        private void SetText(string path, string text)
        {
            transform.Find(path).GetComponent<TMP_Text>().text = text;
        }

        private void SetNumber(string path, string format, float value)
        {
            transform.Find(path).GetComponent<TMP_Text>().SetText(format, value);
        }

        private void Active(string path, bool active)
        {
            transform.Find(path).gameObject.SetActive(active);
        }
    }
}
