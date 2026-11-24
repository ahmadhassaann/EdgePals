using System.Collections;
using System.IO;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P12 screenshots into _TempPlanning/Screenshots/P12_*.png: the main menu "Today" panel,
    /// the sticker album (a new sticker being stuck in), the trophy shelf, a level-up
    /// celebration, a golden paw on the track, and the results reward panel. Explicit.
    /// </summary>
    [Explicit]
    [Category("Showcase")]
    public sealed class ProgressionShowcaseCapture
    {
        [TearDown]
        public void TearDown()
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            SafeAreaFitter.SimulatedSafeArea = default;
            ServiceLocator.Clear();
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator CaptureProgression()
        {
            ServiceLocator.Clear();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            MenuRoot root = null;
            while ((root = Object.FindAnyObjectByType<MenuRoot>()) == null || root.Router.Top == null)
            {
                yield return null;
            }

            ScreenRouter router = root.Router;
            ProfileService profile = ProfileService.Ensure();
            SaveData data = profile.Data;
            data.pawCoins = 340;
            data.totalStars = 9;
            data.pawLevel = 2;
            data.GetOrCreateCupRecord("sunny_cup").bestTrophy = 3;
            data.GetOrCreateCupRecord("splash_cup").bestTrophy = 1;
            data.letterHunt.foundMask = 0b0101;
            foreach (string sticker in new[] { "paw.meadow_01.0", "paw.meadow_01.1", "paw.meadow_river_01.0", "mission.meadow" })
            {
                data.stickerIds.Add(sticker);
                data.placedStickerIds.Add(sticker);
            }

            data.stickerIds.Add("paw.grand_tour_01.1");
            MissionDay day = profile.EnsureTodaysMissions();
            if (day.progress.Count == 3)
            {
                day.progress[0] = 7;
                day.progress[1] = 999;
                day.done[1] = true;
            }

            profile.Commit();
            while (profile.TryTakeCelebration(out _))
            {
            }

            router.Home();
            router.Find<MainMenuScreen>().Resume();
            yield return new WaitForSeconds(0.6f);
            yield return Shot(router.transform, folder, "P12_01_Main");

            router.Push("album");
            yield return new WaitForSeconds(0.2f);
            yield return Shot(router.transform, folder, "P12_02_Album_Placing");
            yield return new WaitForSeconds(1f);
            yield return Shot(router.transform, folder, "P12_03_Album");
            router.Back();

            router.Push("trophies");
            yield return new WaitForSeconds(0.6f);
            yield return Shot(router.transform, folder, "P12_04_Trophies");
            router.Back();

            profile.AddPetXp("biscuit", 200);
            Celebrations.ShowNext(router, root.Context);
            yield return new WaitForSeconds(0.5f);
            yield return Shot(router.transform, folder, "P12_05_LevelUp");
            while (router.Top.IsPopup)
            {
                router.Pop();
            }

            // A quick race: a golden paw on the track, then the reward panel.
            router.Find<MainMenuScreen>().QuickRace();
            ((PetSelectScreen)router.Top).Choose();
            ((RaceSetupScreen)router.Top).Go();
            bool pawShot = false;
            float started = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != "Results" && Time.realtimeSinceStartup - started < 400f)
            {
                bool inRace = SceneManager.GetActiveScene().name == "Race01";
                Time.timeScale = inRace ? (pawShot ? 8f : 2f) : 1f;
                if (inRace && !pawShot && ServiceLocator.TryGet(out RaceManager manager) && manager.Player != null)
                {
                    foreach (SpecialPickup pickup in Object.FindObjectsByType<SpecialPickup>(FindObjectsSortMode.None))
                    {
                        float ahead = pickup.transform.position.z - manager.Player.DistanceTravelled;
                        if (pickup.enabled && ahead > 7f && ahead < 12f)
                        {
                            Time.timeScale = 1f;
                            Canvas hud = Object.FindAnyObjectByType<Canvas>();
                            yield return MenuShowcaseCapture.Capture(hud, 1280, 720, Path.Combine(folder, "P12_06_GoldenPaw_16x9.png"));
                            pawShot = true;
                            break;
                        }
                    }
                }

                yield return null;
            }

            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.8f);
            var results = Object.FindAnyObjectByType<ResultsScreen>();
            Assert.IsNotNull(results);
            yield return Shot(results.transform, folder, "P12_07_Results");
        }

        private static IEnumerator Shot(Transform anyUnderCanvas, string folder, string name)
        {
            Canvas canvas = anyUnderCanvas.GetComponentInParent<Canvas>().rootCanvas;
            SafeAreaFitter.SimulatedSafeArea = default;
            yield return MenuShowcaseCapture.Capture(canvas, 1280, 720, Path.Combine(folder, name + "_16x9.png"));
        }
    }
}
