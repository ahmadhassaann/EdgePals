using System.Collections;
using System.IO;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.Scoring;
using EdgePals.Session;
using EdgePals.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P12 in the real scenes: a race spawns its golden paws and the hunt letter, a golden paw
    /// picked up becomes an album sticker, the reward banked equals the reward table, the Paw
    /// Level multiplier reaches the pet's score; an Endless personal best saves a ghost that
    /// the next run shows; the new menu screens have no dead buttons and Back works.
    /// </summary>
    public sealed class ProgressionPlayModeTests
    {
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
            if (ServiceLocator.TryGet(out SessionService service) && service.Current != null)
            {
                service.Shutdown();
            }

            ServiceLocator.Clear();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Race_GoldenPawBecomesSticker_RewardMatchesTable_PawLevelBoostsScore()
        {
#if UNITY_EDITOR
            SessionCatalog catalog = LoadCatalog();
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            ProfileService profile = ProfileService.Ensure();
            profile.Data.pawLevel = 5;
            ServiceLocator.TryGet(out RaceManager previous);
            TrackDefinitionHolder track = new TrackDefinitionHolder(catalog.Cups[0].Rounds[0]);
            Assert.IsTrue(service.StartSingleRace(track.Track));
            yield return WaitForNewRace(previous);

            ServiceLocator.TryGet(out RaceManager manager);
            ServiceLocator.TryGet(out RaceDirector director);
            ServiceLocator.TryGet(out RaceEvents events);
            int paws = 0;
            int letters = 0;
            foreach (PlannedSpecial special in director.PlannedSpecials)
            {
                paws += special.Kind == SpecialPickupKind.GoldenPaw ? 1 : 0;
                letters += special.Kind == SpecialPickupKind.Letter ? 1 : 0;
            }

            Assert.AreEqual(profile.Progression.GoldenPawsPerTrack, paws, "Golden paws are planned on the track.");
            Assert.AreEqual(1, letters, "This race hides a P-A-W-S letter.");
            int coinsBefore = profile.Data.pawCoins;

            Time.timeScale = 8f;
            bool spawned = false;
            bool picked = false;
            float started = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != "Results" && Time.realtimeSinceStartup - started < 240f)
            {
                Time.timeScale = SceneManager.GetActiveScene().name == "Race01" ? 8f : 1f;
                if (!picked && manager != null && manager.State == RaceState.Racing)
                {
                    foreach (SpecialPickup pickup in Object.FindObjectsByType<SpecialPickup>(FindObjectsSortMode.None))
                    {
                        if (pickup.Kind == SpecialPickupKind.GoldenPaw && pickup.isActiveAndEnabled)
                        {
                            spawned = true;
                        }
                    }

                    if (spawned)
                    {
                        // The child's pet takes paw 0 (same event the pickup raises).
                        events.Raise(new RaceEventData(RaceEventType.GoldenPawCollected, manager.Player.RacerId, manager.ElapsedSeconds,
                            manager.Player.DistanceTravelled, 1, 0f, 0));
                        picked = true;
                        ServiceLocator.TryGet(out ScoreSystem scores);
                        Assert.AreEqual(1.5f, scores.For(manager.Player.RacerId).BonusMultiplier, 1e-4f, "Paw Level 5 = score x1.5.");
                    }
                }

                yield return null;
            }

            Time.timeScale = 1f;
            Assert.IsTrue(spawned, "A golden paw appeared on the track.");
            Assert.AreEqual("Results", SceneManager.GetActiveScene().name);
            RaceResults results = service.Current.RoundResults[service.Current.RoundResults.Count - 1];
            RaceReward expected = profile.Progression.Rewards.Calculate(results);
            Assert.AreEqual(expected.TotalCoins, profile.LastReward.TotalCoins, "The banked reward is the table's.");
            Assert.AreEqual(expected.Stars, profile.LastReward.Stars);
            Assert.GreaterOrEqual(profile.Data.pawCoins - coinsBefore, expected.TotalCoins);
            Assert.IsTrue(profile.HasSticker(StickerAlbum.PawStickerId(track.Track.TrackId, 0)), "The golden paw is an album sticker.");
            Assert.Greater(profile.PetXp(profile.LastXpPetId), 0, "The pet earned XP.");
#else
            yield break;
#endif
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Endless_PersonalBest_SavesGhost_NextRunShowsIt()
        {
#if UNITY_EDITOR
            string ghostPath = GhostRun.FilePath;
            string backup = ghostPath + ".testbackup";
            if (File.Exists(ghostPath))
            {
                File.Copy(ghostPath, backup, true);
                File.Delete(ghostPath);
            }

            string saveFile = "edgepals_p12_play_" + System.Guid.NewGuid().ToString("N") + ".json";
            var save = new SaveService(saveFile);
            save.Initialize();
            ServiceLocator.Register<ISaveService>(save);
            try
            {
                SessionCatalog catalog = LoadCatalog();
                yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
                SessionService service = SessionService.Ensure(catalog);
                ProfileService profile = ProfileService.Ensure();
                Assert.IsTrue(profile.IsPersistent);
                ServiceLocator.TryGet(out RaceManager previous);
                Assert.IsTrue(service.StartEndless(catalog.EndlessTrack, null, 777));
                yield return WaitForNewRace(previous);
                ServiceLocator.TryGet(out RaceManager manager);
                Time.timeScale = 6f;
                float started = Time.realtimeSinceStartup;
                while ((manager.State != RaceState.Racing || manager.ElapsedSeconds < 12f) && Time.realtimeSinceStartup - started < 60f)
                {
                    yield return null;
                }

                manager.EndRaceNow();
                while (manager != null && manager.State != RaceState.Results && Time.realtimeSinceStartup - started < 90f)
                {
                    yield return null;
                }

                Time.timeScale = 1f;
                yield return null;
                Assert.IsTrue(profile.LastRaceNewBest, "The first run is a personal best.");
                Assert.Greater(profile.Data.endlessBestScore, 0);
                Assert.IsTrue(File.Exists(ghostPath), "The best run's ghost is saved in its own file.");
                var ghost = new GhostRun();
                Assert.IsTrue(ghost.Load(ghostPath));
                Assert.Greater(ghost.Count, 20);

                // The next Endless run races against it.
                ServiceLocator.TryGet(out previous);
                Assert.IsTrue(service.StartEndless(catalog.EndlessTrack, null, 778));
                yield return WaitForNewRace(previous);
                yield return null;
                yield return null;
                Assert.IsNotNull(GameObject.Find("EndlessGhost"), "The ghost marker is in the next run.");
            }
            finally
            {
                Time.timeScale = 1f;
                File.Delete(Path.Combine(Application.persistentDataPath, saveFile));
                File.Delete(Path.Combine(Application.persistentDataPath, saveFile + ".bak"));
                if (File.Exists(ghostPath))
                {
                    File.Delete(ghostPath);
                }

                if (File.Exists(backup))
                {
                    File.Move(backup, ghostPath);
                }
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator NewScreens_NoDeadButtons_BackReturnsHome()
        {
            RacePause.Clear();
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            MenuRoot root = null;
            float started = Time.realtimeSinceStartup;
            while (((root = Object.FindAnyObjectByType<MenuRoot>()) == null || root.Router.Top == null) && Time.realtimeSinceStartup - started < 10f)
            {
                yield return null;
            }

            ScreenRouter router = root.Router;
            while (router.Top.IsPopup)
            {
                router.Pop();
            }

            Assert.IsNotNull(router.Top.transform.Find("Missions"), "The Today panel is on the home screen.");
            Assert.IsTrue(router.Top.transform.Find("Missions/Gift").GetComponent<HudButton>().HasListeners, "The gift button works.");
            foreach (string id in new[] { "album", "trophies" })
            {
                router.Find<MainMenuScreen>();
                if (id == "album")
                {
                    router.Find<MainMenuScreen>().Stickers();
                }
                else
                {
                    router.Find<MainMenuScreen>().Trophies();
                }

                yield return null;
                Assert.AreEqual(id, router.Top.ScreenId);
                foreach (HudButton button in router.Top.GetComponentsInChildren<HudButton>(false))
                {
                    Assert.IsTrue(button.HasListeners, "Dead button '" + button.name + "' on " + id + ".");
                }

                router.Back();
                yield return null;
                Assert.AreEqual("main", router.Top.ScreenId);
            }
        }

        private sealed class TrackDefinitionHolder
        {
            public readonly EdgePals.Data.TrackDefinition Track;

            public TrackDefinitionHolder(EdgePals.Data.TrackDefinition track)
            {
                Track = track;
            }
        }

        private static IEnumerator WaitForNewRace(RaceManager previous)
        {
            for (int i = 0; i < 600; i++)
            {
                yield return null;
                if (ServiceLocator.TryGet(out RaceManager manager) && manager != null && !ReferenceEquals(manager, previous) &&
                    manager.Player != null && ServiceLocator.TryGet(out RaceDirector director) && director.Plan != null)
                {
                    yield break;
                }
            }
        }

#if UNITY_EDITOR
        private static SessionCatalog LoadCatalog()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SessionCatalog>("Assets/EdgePals/Data/Session/SessionCatalog.asset");
            Assert.IsNotNull(catalog, "Build the session content first (Build Everything).");
            return catalog;
        }
#endif
    }
}
