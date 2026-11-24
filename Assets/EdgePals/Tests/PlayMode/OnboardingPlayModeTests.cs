using System.Collections;
using System.Collections.Generic;
using System.Text;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Onboarding;
using EdgePals.Player;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.UI;
using EdgePals.Visuals;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P15 in Play mode:
    ///   - Puppy School end to end with a simulated first-time child, who only ever does what the
    ///     ghost hand shows (after a short "reaction time"): every lesson is reached, the game
    ///     slows for each one, each move shows its feedback in the same frame, the race finishes,
    ///     the tutorial counts as done and the session returns to the menu;
    ///   - Tap Controls drive the pet, Large HUD scales the HUD, and Reduce Motion removes the
    ///     camera punch, shakes and the screen flash;
    ///   - the juice (sparkles, confetti, oops stars, wobbling props, flashes, rolling counters)
    ///     runs without per-frame garbage.
    /// </summary>
    public sealed class OnboardingPlayModeTests
    {
        private ISettingsService _previousSettings;
        private bool _replacedSettings;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            RacePause.Clear();
            if (_replacedSettings)
            {
                ServiceLocator.Unregister<ISettingsService>();
                if (_previousSettings != null)
                {
                    ServiceLocator.Register(_previousSettings);
                }

                _replacedSettings = false;
            }

            if (ServiceLocator.TryGet(out SessionService service) && service.Current != null)
            {
                service.Shutdown();
                ServiceLocator.Unregister<SessionService>();
            }
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PuppySchool_SimulatedFirstTimeChild_FinishesEveryLesson()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SessionCatalog>("Assets/EdgePals/Data/Session/SessionCatalog.asset");
            Assert.IsNotNull(catalog, "Build Everything first.");
            Assert.IsNotNull(catalog.TutorialTrack, "No Puppy School track in the session catalog.");

            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            ServiceLocator.TryGet(out RaceManager previous);
            Assert.IsTrue(service.StartTutorial(catalog.TutorialTrack));

            RaceManager manager = null;
            TutorialDirector tutorial = null;
            for (int i = 0; i < 600 && tutorial == null; i++)
            {
                yield return null;
                if (ServiceLocator.TryGet(out RaceManager m) && m != null && !ReferenceEquals(m, previous) && m.Player != null &&
                    ServiceLocator.TryGet(out TutorialDirector t) && t != null)
                {
                    manager = m;
                    tutorial = t;
                }
            }

            Assert.IsNotNull(tutorial, "The tutorial scene never set itself up.");
            Assert.AreEqual(1, manager.Participants.Count, "Puppy School has no rivals.");
            Assert.IsTrue(ServiceLocator.TryGet(out RaceEvents events));

            RunnerController runner = manager.Player.Runner;
            var profile = EdgePals.Progression.ProfileService.Ensure();
            int moveEvents = 0;
            int stumbles = 0;
            events.Any += e =>
            {
                if (e.RacerId != manager.Player.RacerId)
                {
                    return;
                }

                if (e.Type == RaceEventType.Jumped || e.Type == RaceEventType.Slid || e.Type == RaceEventType.LaneChanged ||
                    e.Type == RaceEventType.SignatureUsed)
                {
                    moveEvents++;
                }
                else if (e.Type == RaceEventType.ObstacleHit)
                {
                    stumbles++;
                }
            };

            CoachWidget coach = Object.FindAnyObjectByType<CoachWidget>();
            Assert.IsNotNull(coach, "The race HUD has no coach.");

            float minScale = 1f;
            bool handSeen = false;
            bool captionSeen = false;
            float gestureSince = -1f;
            int lessonsAnswered = 0;
            var log = new StringBuilder();
            var feedbackFailures = new List<string>();
            float started = Time.realtimeSinceStartup;

            while (!manager.Player.HasFinished && Time.realtimeSinceStartup - started < 300f)
            {
                yield return null;
                minScale = Mathf.Min(minScale, Time.timeScale);
                handSeen |= coach.HandShown;
                captionSeen |= coach.ShownKey != null;

                if (tutorial.Gesture == TutorialGesture.None)
                {
                    gestureSince = -1f;
                    continue;
                }

                if (gestureSince < 0f)
                {
                    gestureSince = Time.realtimeSinceStartup;
                    continue;
                }

                // A child takes a moment to copy the hand.
                if (Time.realtimeSinceStartup - gestureSince < 0.4f)
                {
                    continue;
                }

                RunnerCommand command = tutorial.ExpectedCommand;
                int before = moveEvents;
                runner.IssueCommand(command);
                lessonsAnswered++;
                log.Append(' ').Append(command).Append("@").Append(manager.ElapsedSeconds.ToString("0.0")).Append('s');

                // Feedback in the same frame: the move's event (which the sound, the animation,
                // the dust and the HUD all react to) has already been raised.
                if (moveEvents == before)
                {
                    feedbackFailures.Add(command.ToString());
                }

                gestureSince = -1f;
            }

            Debug.Log("[EdgePals test] P15 Puppy School: lessons done " + tutorial.LessonsDone + ", answered " + lessonsAnswered +
                      " (" + log + " ), stumbles " + stumbles + ", slowest time scale " + minScale.ToString("0.00") + ", race " +
                      manager.ElapsedSeconds.ToString("0.0") + "s, real " + (Time.realtimeSinceStartup - started).ToString("0") + "s.");

            Assert.IsTrue(manager.Player.HasFinished, "The child never reached the finish.");
            Assert.IsTrue(tutorial.TaughtLane, "Lane change lesson.");
            Assert.IsTrue(tutorial.TaughtJump, "Jump lesson.");
            Assert.IsTrue(tutorial.TaughtSlide, "Slide lesson.");
            Assert.IsTrue(tutorial.TaughtSignature, "Signature move lesson.");
            Assert.GreaterOrEqual(tutorial.LessonsDone, 7, "Lane, jump, slide, coins, Zoomies, signature and finish.");
            Assert.LessOrEqual(minScale, 0.31f, "Lessons slow the game to 30% or less.");
            Assert.IsTrue(handSeen, "The ghost hand was shown.");
            Assert.IsTrue(captionSeen, "Captions were shown.");
            Assert.IsEmpty(feedbackFailures, "Moves without same-frame feedback: " + string.Join(", ", feedbackFailures));
            Assert.IsTrue(profile.TutorialDone, "Finishing Puppy School marks it done.");

            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Assert.AreEqual(1f, Time.timeScale, 0.001f, "Normal speed after the finish.");

            // The flash works with Reduce Motion off (it is on in the next test).
            ScreenFlashWidget flash = Object.FindAnyObjectByType<ScreenFlashWidget>();
            Assert.IsNotNull(flash);
            int flashes = flash.FlashCount;
            flash.Flash();
            Assert.AreEqual(flashes + 1, flash.FlashCount);

            // No results screen: back to the menu.
            float waitFrom = Time.realtimeSinceStartup;
            while (service.Current != null && Time.realtimeSinceStartup - waitFrom < 20f)
            {
                yield return null;
            }

            Assert.IsNull(service.Current, "Puppy School ends the session (back to the menu, no results screen).");
            yield return null;
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator TapControls_LargeHud_ReduceMotion()
        {
            UseSettings(reduceMotion: true, largeHud: true, tapControls: true);
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            yield return WaitForRacing(manager);

            TapControlsWidget tap = Object.FindAnyObjectByType<TapControlsWidget>();
            HudController hud = Object.FindAnyObjectByType<HudController>();
            RaceCameraFollow follow = Object.FindAnyObjectByType<RaceCameraFollow>();
            ScreenFlashWidget flash = Object.FindAnyObjectByType<ScreenFlashWidget>();
            Assert.IsNotNull(tap);
            Assert.IsNotNull(hud);
            Assert.IsNotNull(follow);
            Assert.IsNotNull(flash);
            Assert.IsTrue(hud.IsBound);
            Assert.IsTrue(tap.IsShown, "Tap Controls on: the buttons are on screen.");
            Assert.IsTrue(hud.IsLarge, "Large HUD on: the HUD is scaled up.");

            // Tap controls: a press acts at once, like a swipe.
            RunnerController runner = manager.Player.Runner;
            yield return WaitUntilFree(runner);
            tap.Slide.SimulatePress();
            Assert.IsTrue(runner.IsSliding, "The slide button slides in the same frame. State: input " + runner.InputEnabled +
                ", jumping " + runner.IsJumping + ", lane change " + runner.Lane.IsChangingLanes);
            yield return WaitUntilFree(runner);
            tap.Jump.SimulatePress();
            Assert.IsTrue(runner.IsJumping, "The jump button jumps in the same frame. State: input " + runner.InputEnabled +
                ", sliding " + runner.IsSliding + ", time scale " + Time.timeScale + ", race " + manager.State + ", finished " +
                manager.Player.HasFinished + ", puppet " + runner.IsPuppet + ", filter " + (runner.CommandFilter != null));
            yield return WaitUntilFree(runner);
            int lane = runner.CurrentLane;
            (lane > 0 ? tap.Left : tap.Right).SimulatePress();
            Assert.AreNotEqual(lane, runner.CurrentLane, "The arrow buttons change lane.");

            // Reduce Motion: no punch, no flash.
            Assert.IsTrue(follow.ReduceMotion, "The race camera follows Reduce Motion.");
            Assert.IsTrue(flash.ReduceMotion);
            Camera camera = follow.GetComponent<Camera>();
            float fovRise = 0f;
            yield return MeasurePunch(follow, camera, r => fovRise = r);
            Assert.Less(fovRise, 1f, "No camera punch with Reduce Motion.");
            flash.Flash();
            Assert.AreEqual(0, flash.FlashCount, "No screen flash with Reduce Motion.");
            Assert.IsFalse(flash.IsShowing);

            // And the same camera does punch when Reduce Motion is off.
            follow.ReduceMotion = false;
            yield return MeasurePunch(follow, camera, r => fovRise = r);
            Assert.Greater(fovRise, 3f, "The camera punches on a power-up normally.");
        }

        [UnityTest]
        public IEnumerator Juice_RunsWithoutPerFrameAllocations()
        {
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceEvents events));
            yield return WaitForRacing(manager);
            RaceJuice juice = Object.FindAnyObjectByType<RaceJuice>();
            ScreenFlashWidget flash = Object.FindAnyObjectByType<ScreenFlashWidget>();
            Assert.IsNotNull(juice, "The race scene has no RaceJuice (rebuild Race01).");
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            long baseline = 0;
            yield return Median(gc, manager, null, v => baseline = v);

            // Every frame one juicy event for the child's pet, in rotation.
            RaceParticipant player = manager.Player;
            RaceEventType[] types =
            {
                RaceEventType.CoinCollected, RaceEventType.StarCollected, RaceEventType.CheckpointReached,
                RaceEventType.PowerUpStarted, RaceEventType.CoinCollected, RaceEventType.ObstacleHit
            };
            int frame = 0;
            System.Action fire = () =>
            {
                RaceEventType type = types[frame % types.Length];
                events.Raise(new RaceEventData(type, player.RacerId, manager.ElapsedSeconds, player.DistanceTravelled, player.Runner.CurrentLane, 9f,
                    type == RaceEventType.CheckpointReached ? 1 : 0));
                if (flash != null && frame % 10 == 0)
                {
                    flash.Flash();
                }

                frame++;
            };

            // Warm-up pass (first emission of each kind), then the measured pass.
            yield return Median(gc, manager, fire, v => { });
            int emittedBefore = juice.EmittedCount;
            long juicy = 0;
            yield return Median(gc, manager, fire, v => juicy = v);
            gc.Dispose();

            Debug.Log("[EdgePals test] P15 juice GC, median bytes per frame: baseline=" + baseline + " juice=" + juicy + ", particles emitted " +
                      (juice.EmittedCount - emittedBefore) + " over 60 frames.");
            Assert.Greater(juice.EmittedCount, emittedBefore, "The juice should be emitting.");
            Assert.LessOrEqual(juicy, baseline + 16, "Juice allocates every frame.");
        }

        // -----------------------------------------------------------------

        private void UseSettings(bool reduceMotion, bool largeHud, bool tapControls)
        {
            ServiceLocator.TryGet(out _previousSettings);
            if (_previousSettings != null)
            {
                ServiceLocator.Unregister<ISettingsService>();
            }

            var settings = new TestSettings { ReduceMotion = reduceMotion, LargeHud = largeHud, TapControls = tapControls };
            ServiceLocator.Register<ISettingsService>(settings);
            _replacedSettings = true;
        }

        private static IEnumerator WaitForRacing(RaceManager manager)
        {
            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Racing && Time.realtimeSinceStartup - started < 30f)
            {
                yield return null;
            }

            Assert.AreEqual(RaceState.Racing, manager.State, "The race never started.");
        }

        /// <summary>Waits until the pet is on the ground, not sliding, not stumbling.</summary>
        private static IEnumerator WaitUntilFree(RunnerController runner)
        {
            // Free for a fifth of a second of game time in a row, not just between two moves.
            // (Measured in time, not frames: batch mode runs uncapped, thousands of frames a second.)
            float freeFor = 0f;
            float started = Time.realtimeSinceStartup;
            while (freeFor < 0.2f && Time.realtimeSinceStartup - started < 10f)
            {
                yield return null;
                bool free = !runner.IsJumping && !runner.IsSliding && runner.InputEnabled && !runner.Lane.IsChangingLanes;
                freeFor = free ? freeFor + Time.deltaTime : 0f;
            }
        }

        private static IEnumerator MeasurePunch(RaceCameraFollow follow, Camera camera, System.Action<float> result)
        {
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            float before = camera.fieldOfView;
            follow.Punch(10f);
            float peak = before;
            for (int i = 0; i < 4; i++)
            {
                yield return null;
                peak = Mathf.Max(peak, camera.fieldOfView);
            }

            result(peak - before);
        }

        private static IEnumerator Median(ProfilerRecorder gc, RaceManager manager, System.Action perFrame, System.Action<long> result)
        {
            var frames = new List<long>(60);
            for (int i = 0; i < 60 && manager.State == RaceState.Racing; i++)
            {
                perFrame?.Invoke();
                yield return null;
                if (gc.Valid)
                {
                    frames.Add(gc.LastValue);
                }
            }

            frames.Sort();
            result(frames.Count > 0 ? frames[frames.Count / 2] : 0);
        }

        /// <summary>In-memory settings, so the test never touches the player's real preferences.</summary>
        private sealed class TestSettings : ISettingsService
        {
            public float MusicVolume { get; set; } = 1f;
            public float SfxVolume { get; set; } = 1f;
            public bool VibrationEnabled { get; set; }
            public string LanguageCode { get; set; } = "en";
            public bool LeftHanded { get; set; }
            public bool ReduceMotion { get; set; }
            public bool LargeHud { get; set; }
            public bool TapControls { get; set; }
            public event System.Action SettingsChanged;

            public void Save()
            {
                SettingsChanged?.Invoke();
            }

            public void ResetToDefaults()
            {
            }

            public void Initialize()
            {
            }

            public void Shutdown()
            {
            }
        }
    }
}
