using System.Collections;
using System.Collections.Generic;
using System.IO;
using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P10 acceptance tests, driven through the real screens (no Console):
    ///   1. Grand Prix (3 rounds), Quick Race (+ Race Again) and Endless, from the menu back to the menu;
    ///   2. a hat bought and worn shows in the menu, the race and the podium, and survives a restart;
    ///   3. Back navigation everywhere, and no dead buttons;
    ///   4. the language switch updates every visible text;
    ///   5. buttons at least 120 px with an icon or a word;
    ///   6. the parent gate guards online play and reset.
    /// Runs without the bootstrap, so the player's real save file is never touched (test 2 uses
    /// its own temporary file).
    /// </summary>
    public sealed class MenuPlayModeTests
    {
        private const float RaceTimeScale = 8f;

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            ServiceLocator.Clear();
        }

        // -----------------------------------------------------------------
        // 1. Full flows
        // -----------------------------------------------------------------

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator GrandPrix_MenuToThreeRoundsToResultsToMenu()
        {
            ScreenRouter router = null;
            yield return LoadMenu(r => router = r);
            router.Find<MainMenuScreen>().Play();
            Assert.IsInstanceOf<PetSelectScreen>(router.Top);
            ((PetSelectScreen)router.Top).Choose();
            Assert.IsInstanceOf<RaceSetupScreen>(router.Top, "Grand Prix goes on to cup select.");
            var setup = (RaceSetupScreen)router.Top;
            Assert.AreEqual(5, setup.ChoiceCount, "Five cups.");
            setup.SetDifficulty(0);
            setup.Go();

            ProfileService profile = ProfileService.Ensure();
            SessionService sessions = SessionService.Ensure();
            CupDefinition cup = sessions.Current != null ? sessions.Current.Cup : null;
            Assert.IsNotNull(cup, "A cup session started.");
            Assert.AreEqual(AiSkillTier.Easy, sessions.Current.Difficulty, "The chosen difficulty is used.");

            int resultsScreens = 0;
            bool sawCupPage = false;
            yield return PlayUntilMenu(results =>
            {
                resultsScreens++;
                if (sessions.Current != null && sessions.Current.IsComplete)
                {
                    results.ShowCupPage();
                    sawCupPage = results.CupPageShowing;
                    results.GoToMenu();
                }
                else
                {
                    results.NextRound();
                }
            }, 300f);

            Assert.AreEqual(3, resultsScreens, "Three rounds, each with a results screen.");
            Assert.IsTrue(sawCupPage, "The cup ends on its podium page.");
            Assert.AreEqual(3, profile.RacesFinished);
            Assert.GreaterOrEqual(profile.BestTrophy(cup.CupId), 0, "The trophy was recorded.");
            Assert.Greater(profile.Coins, 0, "Coins were banked.");
            Debug.Log("[EdgePals test] P10 Grand Prix via menus: trophy " + (TrophyTier)profile.BestTrophy(cup.CupId) + ", " +
                      profile.Coins + " coins, " + profile.Stars + " stars.");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator QuickRace_WithRaceAgain_AndEndless_BackToMenu()
        {
            ScreenRouter router = null;
            yield return LoadMenu(r => router = r);
            router.Find<MainMenuScreen>().QuickRace();
            ((PetSelectScreen)router.Top).Choose();
            var setup = (RaceSetupScreen)router.Top;
            Assert.Greater(setup.ChoiceCount, 10, "Every track is listed.");
            setup.Choose(0);
            setup.Go();

            int results = 0;
            yield return PlayUntilMenu(screen =>
            {
                results++;
                if (results == 1)
                {
                    screen.RaceAgain();
                }
                else
                {
                    screen.GoToMenu();
                }
            }, 200f);
            Assert.AreEqual(2, results, "Race Again ran the same race again.");

            yield return LoadMenu(r => router = r);
            router.Find<MainMenuScreen>().Endless();
            ((PetSelectScreen)router.Top).Choose();
            yield return PlayUntilMenu(screen =>
            {
                Assert.IsTrue(screen.Results.IsEndless);
                screen.GoToMenu();
            }, 200f);

            Assert.AreEqual(3, ProfileService.Ensure().RacesFinished);
        }

        // -----------------------------------------------------------------
        // 2. Wardrobe item everywhere, and after a restart
        // -----------------------------------------------------------------

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator BoughtHat_ShowsInMenuRaceAndPodium_AndPersists()
        {
            string file = "edgepals_test_" + System.Guid.NewGuid().ToString("N") + ".json";
            var save = new SaveService(file);
            save.Initialize();
            ServiceLocator.Register<ISaveService>(save);
            try
            {
                ScreenRouter router = null;
                yield return LoadMenu(r => router = r);
                ProfileService profile = ProfileService.Ensure();
                Assert.IsTrue(profile.IsPersistent);
                profile.AddCoins(200);

                router.Find<MainMenuScreen>().Wardrobe();
                var wardrobe = (WardrobeScreen)router.Top;
                wardrobe.SelectTab(CosmeticSlot.Hat);
                CosmeticItemDefinition hat = CosmeticsService.Ensure().Catalog.Find("hat_party");
                wardrobe.SelectItem(hat);
                wardrobe.Act();
                string petId = wardrobe.PetId;
                Assert.IsTrue(CosmeticsService.Ensure().IsEquipped(petId, hat), "Bought and worn.");
                Assert.AreEqual(160, profile.Coins);
                yield return null;
                PetCosmetics menuPet = Object.FindAnyObjectByType<MenuRoot>().Context.Stage.CosmeticsOf(petId);
                AssertWearing(menuPet, hat, "menu");

                router.Back();
                router.Find<MainMenuScreen>().QuickRace();
                ((PetSelectScreen)router.Top).Choose();
                ((RaceSetupScreen)router.Top).Go();
                yield return WaitForScene("Race01", 30f);
                yield return WaitFor(() => ServiceLocator.TryGet(out RaceManager m) && m.Player != null, 10f);
                yield return null;
                ServiceLocator.TryGet(out RaceManager manager);
                AssertWearing(manager.Player.GetComponent<PetCosmetics>(), hat, "race");

                bool checkedPodium = false;
                yield return PlayUntilMenu(screen =>
                {
                    foreach (PetCosmetics pet in Object.FindObjectsByType<PetCosmetics>(FindObjectsSortMode.None))
                    {
                        if (pet.PetId == petId)
                        {
                            AssertWearing(pet, hat, "podium");
                            checkedPodium = true;
                        }
                    }

                    screen.GoToMenu();
                }, 200f);
                Assert.IsTrue(checkedPodium, "The player's pet stood on the podium wearing the hat.");

                var restarted = new SaveService(file);
                restarted.Initialize();
                CollectionAssert.Contains(restarted.Data.ownedCosmeticIds, "hat_party");
                Assert.AreEqual("hat_party", restarted.Data.GetOrCreateLoadout(petId).Get((int)CosmeticSlot.Hat), "Still worn after a restart.");
            }
            finally
            {
                foreach (string candidate in new[] { save.SaveFilePath, save.SaveFilePath + ".bak", save.SaveFilePath + ".tmp" })
                {
                    if (File.Exists(candidate))
                    {
                        File.Delete(candidate);
                    }
                }
            }
        }

        private static void AssertWearing(PetCosmetics pet, CosmeticItemDefinition item, string where)
        {
            Assert.IsNotNull(pet, "No PetCosmetics on the pet in the " + where + ".");
            Assert.AreEqual(item, pet.Showing(item.Slot), "The " + where + " pet should wear " + item.ItemId + ".");
            Transform head = FindDeep(pet.transform, PetCosmetics.HeadPoint);
            Assert.IsNotNull(head);
            Assert.IsNotNull(head.Find(item.ItemId), "The hat model sits on the head in the " + where + ".");
        }

        // -----------------------------------------------------------------
        // 3. Back, and no dead buttons
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator BackNavigatesEverywhere_AndNoButtonIsDead()
        {
            ScreenRouter router = null;
            yield return LoadMenu(r => router = r);
            AssertNoDeadButtons(router, "main");

            var visits = new (string id, object arg)[]
            {
                ("petselect", RaceIntent.GrandPrix), ("racesetup", RaceSetupScreen.Kind.Cups), ("racesetup", RaceSetupScreen.Kind.Tracks),
                ("wardrobe", null), ("settings", null), ("howto", null), ("credits", null), ("parentgate", null)
            };
            foreach (var visit in visits)
            {
                Assert.IsTrue(router.Push(visit.id, visit.arg));
                yield return null;
                AssertNoDeadButtons(router, visit.id);
                router.Back();
                yield return null;
                Assert.AreEqual(1, router.Depth, "Back from " + visit.id + " returns home.");
                Assert.AreEqual("main", router.Top.ScreenId);
            }

            // Coming-soon buttons open a card that Back closes.
            router.Find<MainMenuScreen>().Friends();
            Assert.IsInstanceOf<MessagePopup>(router.Top);
            router.Back();
            Assert.AreEqual("main", router.Top.ScreenId);

            // Back on the home screen asks before leaving; No stays.
            router.Back();
            Assert.IsInstanceOf<ConfirmPopup>(router.Top, "Back on the home screen asks to quit.");
            ((ConfirmPopup)router.Top).No();
            Assert.AreEqual("main", router.Top.ScreenId);
        }

        private static void AssertNoDeadButtons(ScreenRouter router, string where)
        {
            foreach (HudButton button in router.Top.GetComponentsInChildren<HudButton>(false))
            {
                Assert.IsTrue(button.HasListeners, "Dead button '" + button.name + "' on " + where + ".");
            }
        }

        // -----------------------------------------------------------------
        // 4. Language
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator LanguageSwitch_UpdatesEveryVisibleText()
        {
            ScreenRouter router = null;
            yield return LoadMenu(r => router = r);
            LocalizationService strings = ServiceLocator.Get<LocalizationService>();
            router.Push("settings");
            var settings = (SettingsScreen)router.Top;
            settings.NextLanguage();
            yield return null;
            Assert.AreEqual("ur", strings.LanguageCode);
            int checkedTexts = 0;
            foreach (LocalizedText label in Object.FindObjectsByType<LocalizedText>(FindObjectsSortMode.None))
            {
                TMP_Text text = label.GetComponent<TMP_Text>();
                Assert.AreEqual(strings.Get(label.Key), text.text, label.name + " did not follow the language.");
                StringAssert.StartsWith(LocalizationService.TodoPrefix, text.text);
                checkedTexts++;
            }

            Assert.GreaterOrEqual(checkedTexts, 4, "Title and the fixed tile labels.");
            TMP_Text graphics = settings.transform.Find("Grid/Graphics/Label").GetComponent<TMP_Text>();
            StringAssert.StartsWith(LocalizationService.TodoPrefix, graphics.text, "Labels that show a state follow too.");

            settings.NextLanguage();
            yield return null;
            Assert.AreEqual("en", strings.LanguageCode);
            Assert.AreEqual("Settings", settings.transform.Find("Title").GetComponent<TMP_Text>().text);
        }

        // -----------------------------------------------------------------
        // 5. Big buttons with icons or words
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator EveryButton_IsAtLeast120px_WithAnIconOrAWord()
        {
            ScreenRouter router = null;
            yield return LoadMenu(r => router = r);
            int count = 0;
            foreach (HudButton button in router.GetComponentsInChildren<HudButton>(true))
            {
                var rect = (RectTransform)button.transform;
                Assert.GreaterOrEqual(rect.rect.width, HudButton.MinTouchSize - 0.5f, button.name + " is too narrow to tap.");
                Assert.GreaterOrEqual(rect.rect.height, HudButton.MinTouchSize - 0.5f, button.name + " is too short to tap.");
                bool icon = button.transform.Find("Art/Icon") != null || button.transform.Find("Art/Head") != null;
                bool words = button.GetComponentsInChildren<TMP_Text>(true).Length > 0;
                Transform label = button.transform.Find("Label");
                Assert.IsTrue(icon || words, button.name + " has neither an icon nor a word.");
                if (label != null)
                {
                    Assert.GreaterOrEqual(label.GetComponent<TMP_Text>().fontSize, 26f, button.name + "'s word is too small to read.");
                }

                count++;
            }

            Assert.Greater(count, 40);
        }

        // -----------------------------------------------------------------
        // 6. Parent gate
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator ParentGate_BlocksOnlinePlayAndReset_UntilSolved()
        {
            ScreenRouter router = null;
            yield return LoadMenu(r => router = r);
            ProfileService profile = ProfileService.Ensure();
            profile.AddCoins(50);
            foreach (MenuScreen screen in router.GetComponentsInChildren<MenuScreen>(true))
            {
                if (!(screen is ParentAreaScreen))
                {
                    Assert.IsNull(screen.transform.Find("Online"), "Online play is only reachable in the parent area.");
                    Assert.IsNull(screen.transform.Find("Reset"), "Reset is only reachable in the parent area.");
                }
            }

            router.Find<MainMenuScreen>().Settings();
            router.Push("parentgate");
            var gate = (ParentGateScreen)router.Top;
            gate.Type(5);
            gate.Submit();
            Assert.AreSame(gate, router.Top, "Nothing opens before the hold.");

            gate.CompleteHold();
            int wrong = gate.Gate.A * gate.Gate.B + 1;
            foreach (char c in wrong.ToString())
            {
                gate.Type(c - '0');
            }

            gate.Submit();
            Assert.AreSame(gate, router.Top, "A wrong answer keeps the gate shut.");

            foreach (char c in (gate.Gate.A * gate.Gate.B).ToString())
            {
                gate.Type(c - '0');
            }

            gate.Submit();
            Assert.IsInstanceOf<ParentAreaScreen>(router.Top, "The right answer opens the parent area.");
            var parents = (ParentAreaScreen)router.Top;
            Assert.IsFalse(profile.OnlineAllowed, "Online play is off by default.");
            parents.ToggleOnline();
            Assert.IsTrue(profile.OnlineAllowed);

            parents.AskReset();
            Assert.IsInstanceOf<ConfirmPopup>(router.Top, "Reset asks first.");
            ((ConfirmPopup)router.Top).Yes();
            Assert.AreEqual(0, profile.Coins, "Progress was reset.");
            Assert.IsFalse(profile.OnlineAllowed, "A reset also switches online play off again.");
        }

        // -----------------------------------------------------------------
        // 1b. Launch: bootstrap -> splash -> menu
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator Launch_ShowsTheSplash_ThenTheMenu_WithEveryService()
        {
            // The bootstrap changes global settings for the device (frame-rate cap, vSync, the
            // detected quality level); later tests measure speed and budgets, so put them back.
            int frameRate = Application.targetFrameRate;
            int vSync = QualitySettings.vSyncCount;
            int quality = QualitySettings.GetQualityLevel();
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            try
            {
                LoadingOverlay overlay = null;
                bool splashShown = false;
                float started = Time.realtimeSinceStartup;
                MenuRoot root = null;
                while (Time.realtimeSinceStartup - started < 30f)
                {
                    overlay = overlay != null ? overlay : Object.FindAnyObjectByType<LoadingOverlay>();
                    splashShown |= overlay != null && overlay.IsShowing;
                    root = Object.FindAnyObjectByType<MenuRoot>();
                    if (root != null && root.Router.Top != null && overlay != null && !overlay.IsShowing)
                    {
                        break;
                    }

                    yield return null;
                }

                Assert.IsTrue(splashShown, "The splash / loading screen showed while the menu loaded.");
                Assert.IsNotNull(root, "The bootstrap went on to the main menu.");
                Assert.AreEqual("main", root.Router.Top.ScreenId);
                Assert.IsTrue(ServiceLocator.IsRegistered<ISaveService>(), "The real save service is in use.");
                Assert.IsTrue(ProfileService.Ensure().IsPersistent, "The profile saves to disk when launched normally.");
                Assert.IsNotNull(CosmeticsService.Ensure().Catalog, "The wardrobe catalog comes from GameConfig.");
                Assert.IsNotNull(ServiceLocator.Get<LocalizationService>().Set, "Every language is loaded.");
            }
            finally
            {
                // The bootstrap lives on (DontDestroyOnLoad): remove it so later tests start clean.
                GameBootstrap bootstrap = Object.FindAnyObjectByType<GameBootstrap>();
                if (bootstrap != null)
                {
                    Object.DestroyImmediate(bootstrap.gameObject);
                }

                Application.targetFrameRate = frameRate;
                QualitySettings.vSyncCount = vSync;
                QualitySettings.SetQualityLevel(quality, true);
            }
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static IEnumerator LoadMenu(System.Action<ScreenRouter> found)
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            MenuRoot root = null;
            yield return WaitFor(() => (root = Object.FindAnyObjectByType<MenuRoot>()) != null && root.Router.Top != null, 10f);
            found(root.Router);
        }

        /// <summary>
        /// Races at speed; on every Results scene hands its screen to <paramref name="onResults"/>
        /// (which must press a button), until the MainMenu scene is back.
        /// </summary>
        private static IEnumerator PlayUntilMenu(System.Action<ResultsScreen> onResults, float realSeconds)
        {
            float started = Time.realtimeSinceStartup;
            ResultsScreen handled = null;

            // A plain flag: the handled screen is destroyed with its scene, and a destroyed
            // object compares equal to null.
            bool sawResults = false;
            while (Time.realtimeSinceStartup - started < realSeconds)
            {
                Scene scene = SceneManager.GetActiveScene();
                if (scene.name == "MainMenu" && Object.FindAnyObjectByType<MenuRoot>() != null &&
                    Time.realtimeSinceStartup - started > 1f && sawResults)
                {
                    Time.timeScale = 1f;
                    yield break;
                }

                if (scene.name == "Results")
                {
                    Time.timeScale = 1f;
                    ResultsScreen results = Object.FindAnyObjectByType<ResultsScreen>();
                    if (results != null && !ReferenceEquals(results, handled))
                    {
                        yield return null;
                        handled = results;
                        sawResults = true;
                        onResults(results);
                    }
                }
                else if (scene.name == "Race01")
                {
                    Time.timeScale = RaceTimeScale;
                }

                yield return null;
            }

            Time.timeScale = 1f;
            Assert.Fail("Did not get back to the menu in time (scene: " + SceneManager.GetActiveScene().name + ").");
        }

        private static IEnumerator WaitForScene(string name, float realSeconds)
        {
            yield return WaitFor(() => SceneManager.GetActiveScene().name == name, realSeconds);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float realSeconds)
        {
            float started = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - started > realSeconds)
                {
                    Assert.Fail("Timed out waiting.");
                }

                yield return null;
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
