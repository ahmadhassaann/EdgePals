using System.Collections;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Endless;
using EdgePals.Race;
using EdgePals.Session;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P08 end to end, through the real session flow (no bootstrap: the race scene creates the
    /// SessionService itself and scene changes fall back to SceneManager):
    ///   - a Grand Prix cup plays three rounds in three different tracks, standings carry over,
    ///     and the cup ends with a podium, a trophy and rewards;
    ///   - an Endless run ends after three stumbles, with the pet sitting down tired;
    ///   - an Endless run lasts over 5 minutes of race time with worlds rotating, the speed
    ///     ramping, and no per-frame allocation or memory growth.
    /// </summary>
    public sealed class SessionPlayModeTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (ServiceLocator.TryGet(out SessionService service) && service.Current != null)
            {
                // Leave no session behind for the next test (EndSession would load a scene).
                service.Shutdown();
                ServiceLocator.Unregister<SessionService>();
            }
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator SunnyCup_ThreeRounds_StandingsCarryOver_TrophyAtTheEnd()
        {
#if UNITY_EDITOR
            SessionCatalog catalog = LoadCatalog();
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);

            RaceSession finished = null;
            var tracksRaced = new List<string>();
            System.Action<RaceSession> onEnded = s => finished = s;
            service.SessionEnded += onEnded;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> onLoaded = (scene, mode) =>
            {
                if (scene.name == "Race01" && service.Current != null && service.Current.CurrentTrack != null)
                {
                    tracksRaced.Add(service.Current.CurrentTrack.TrackId);
                }
            };
            SceneManager.sceneLoaded += onLoaded;

            Assert.IsTrue(service.StartCup(catalog.Cups[0]));
            Time.timeScale = 8f;
            float started = Time.realtimeSinceStartup;
            EdgePals.UI.ResultsScreen handled = null;
            while (finished == null && Time.realtimeSinceStartup - started < 300f)
            {
                Time.timeScale = 8f;

                // P10: after each round the Results scene waits for a button.
                var results = Object.FindAnyObjectByType<EdgePals.UI.ResultsScreen>();
                if (results != null && results != handled && SceneManager.GetActiveScene().name == "Results")
                {
                    yield return null;
                    handled = results;
                    if (service.Current != null && service.Current.IsComplete)
                    {
                        results.GoToMenu();
                    }
                    else
                    {
                        results.NextRound();
                    }
                }

                yield return null;
            }

            SceneManager.sceneLoaded -= onLoaded;
            service.SessionEnded -= onEnded;
            Time.timeScale = 1f;

            Assert.IsNotNull(finished, "The cup did not finish within the time limit.");
            Assert.AreEqual(3, finished.RoundResults.Count, "Three rounds were recorded.");
            Assert.IsTrue(finished.IsComplete);
            CollectionAssert.AllItemsAreUnique(tracksRaced, "Each round raced a different track.");
            Assert.AreEqual(3, tracksRaced.Count);

            int total = 0;
            foreach (CupEntry entry in finished.Standings.Ranked)
            {
                Assert.AreEqual(3, entry.RoundPoints.Count, entry.DisplayName + " should have points from three rounds.");
                total += entry.Points;
            }

            // 25 points are handed out per round (10+7+5+3), plus any all-stars bonuses.
            Assert.GreaterOrEqual(total, 75);
            Assert.LessOrEqual(total, 75 + 3 * 4);
            Debug.Log("[EdgePals test] P08 Sunny Cup: " + string.Join(", ", tracksRaced) + " -> player place " +
                      finished.PlayerCupPlace + ", trophy " + finished.PlayerTrophy + ", reward " + finished.RewardCoins + " coins.");
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Endless_ThreeStumbles_EndTheRunWithATiredPet()
        {
#if UNITY_EDITOR
            SessionCatalog catalog = LoadCatalog();
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            ServiceLocator.TryGet(out RaceManager previous);
            Assert.IsTrue(service.StartEndless(catalog.EndlessTrack, null, 777));
            yield return WaitForEndlessScene(previous);

            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(manager.IsEndless, "The race scene should be set up for Endless.");
            Assert.AreEqual(1, manager.Participants.Count, "Endless is solo.");
            EndlessRun run = Object.FindFirstObjectByType<EndlessRun>();
            Assert.IsNotNull(run);
            Assert.IsTrue(run.enabled);

            var hearts = new List<int>();
            run.HeartsChanged += (left, total) => hearts.Add(left);

            // The test player has no input, so it stumbles on the first obstacles it meets.
            Time.timeScale = 6f;
            float started = Time.realtimeSinceStartup;
            while (manager != null && manager.State != RaceState.Results && Time.realtimeSinceStartup - started < 120f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.IsNotNull(manager.Results, "The run should end with results.");
            Assert.IsTrue(manager.Results.IsEndless);
            Assert.AreEqual(0, run.Hearts);
            CollectionAssert.IsSubsetOf(new[] { 2, 1, 0 }, hearts, "Hearts should go 3 -> 2 -> 1 -> 0.");
            var rig = manager.Player.GetComponent<EdgePals.Pets.PetRigAnimator>();
            Assert.AreEqual(EdgePals.Pets.PetPose.Tired, rig.ForcedPose, "The pet sits down tired.");
            Debug.Log("[EdgePals test] P08 Endless ended after " + manager.Results.PlayerResult.DistanceTravelled.ToString("0") +
                      "m, score " + manager.Results.PlayerResult.Stats.Score + ".");
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Endless_FiveMinutes_WorldsRotate_SpeedRamps_NoGarbage()
        {
#if UNITY_EDITOR
            SessionCatalog catalog = LoadCatalog();
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            ServiceLocator.TryGet(out RaceManager previous);
            Assert.IsTrue(service.StartEndless(catalog.EndlessTrack, null, 4242));
            yield return WaitForEndlessScene(previous);

            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceEvents events));
            EndlessRun run = Object.FindFirstObjectByType<EndlessRun>();
            int worldChanges = 0;
            events.WorldChangedOrAny(data =>
            {
                if (data.Type == RaceEventType.WorldChanged)
                {
                    worldChanges++;
                }
            });

            int logs = 0;
            int seenLogs = 0;
            Application.LogCallback countLog = (m, s, t) => logs++;
            Application.logMessageReceived += countLog;
            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            long racingTotal = 0;
            int racingFrames = 0;
            long waitingTotal = 0;
            int waitingFrames = 0;
            float startSpeed = -1f;
            float topSpeed = 0f;
            long memoryAtOneMinute = 0;
            long memoryAtEnd = 0;
            bool sampledMemory = false;

            Time.timeScale = 10f;
            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Results && manager.ElapsedSeconds < 320f && Time.realtimeSinceStartup - started < 200f)
            {
                yield return null;
                bool logged = logs != seenLogs;
                seenLogs = logs;

                if (manager.State == RaceState.Waiting || manager.State == RaceState.Countdown)
                {
                    if (!logged)
                    {
                        waitingTotal += gc.LastValue;
                        waitingFrames++;
                    }

                    continue;
                }

                // Hearts kept full: this test is about running for a long time, not about stumbling.
                if (run.Hearts < 3)
                {
                    run.SetHearts(3);
                    continue;
                }

                if (!logged && !sampledMemory)
                {
                    racingTotal += gc.LastValue;
                    racingFrames++;
                }

                sampledMemory = false;

                if (ServiceLocator.TryGet(out EdgePals.Gameplay.RaceDirector director))
                {
                    float speed = director.BaseSpeed;
                    if (startSpeed < 0f && speed > 0f)
                    {
                        startSpeed = speed;
                    }

                    topSpeed = Mathf.Max(topSpeed, speed);
                }

                if (memoryAtOneMinute == 0 && manager.ElapsedSeconds > 60f)
                {
                    memoryAtOneMinute = LiveManagedMemory();
                    sampledMemory = true;
                }
            }

            memoryAtEnd = LiveManagedMemory();
            Application.logMessageReceived -= countLog;
            gc.Dispose();
            Time.timeScale = 1f;

            double racingAverage = racingTotal / (double)Mathf.Max(1, racingFrames);
            double waitingAverage = waitingTotal / (double)Mathf.Max(1, waitingFrames);
            Debug.Log("[EdgePals test] P08 Endless long run: " + manager.ElapsedSeconds.ToString("0") + "s race time, " +
                      manager.Player.DistanceTravelled.ToString("0") + "m, " + worldChanges + " world changes, base speed " +
                      startSpeed.ToString("0.00") + " -> " + topSpeed.ToString("0.00") + " m/s, GC " + racingAverage.ToString("0") +
                      " B/frame racing vs " + waitingAverage.ToString("0") + " before GO, managed memory " +
                      (memoryAtOneMinute / 1048576f).ToString("0.0") + " -> " + (memoryAtEnd / 1048576f).ToString("0.0") + " MB.");

            Assert.GreaterOrEqual(manager.ElapsedSeconds, 300f, "The run should last more than 5 minutes.");
            Assert.AreNotEqual(RaceState.Results, manager.State, "The run should still be going.");
            Assert.GreaterOrEqual(worldChanges, 5, "Worlds should rotate about every 45 s.");
            Assert.Greater(topSpeed, startSpeed * 1.1f, "The speed should ramp up (+1% every 20 s).");
            Assert.LessOrEqual(racingAverage, waitingAverage + 32.0, "Endless should not allocate per frame.");
            Assert.Less(memoryAtEnd - memoryAtOneMinute, 4L * 1024 * 1024, "Managed memory should not keep growing.");
#else
            yield break;
#endif
        }

        /// <summary>Waits until the newly loaded race scene (not the one before it) has set itself up for Endless.</summary>
        private static IEnumerator WaitForEndlessScene(RaceManager previous)
        {
            for (int i = 0; i < 300; i++)
            {
                yield return null;
                if (ServiceLocator.TryGet(out RaceManager manager) && manager != null && !ReferenceEquals(manager, previous) &&
                    manager.IsEndless && manager.Player != null)
                {
                    yield break;
                }
            }
        }

        /// <summary>Managed memory still in use after a full collection (garbage excluded).</summary>
        private static long LiveManagedMemory()
        {
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            System.GC.Collect();
            return System.GC.GetTotalMemory(false);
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

    internal static class RaceEventsTestExtensions
    {
        /// <summary>Subscribes to every event (test helper).</summary>
        public static void WorldChangedOrAny(this RaceEvents events, System.Action<RaceEventData> handler)
        {
            events.Any += handler;
        }
    }
}
