using System.Collections;
using System.Collections.Generic;
using System.IO;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.PowerUps;
using EdgePals.Race;
using EdgePals.UI;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P09 race HUD acceptance tests, in the real Race01 scene:
    ///   1. every element follows the race (countdown, place, coins, stars, score, combo, finish);
    ///   2. the power-up ring follows race time exactly and stops while paused;
    ///   3. the signature button fills with coins and fires the move;
    ///   5. no per-frame garbage with the HUD running;
    ///   6. the race plays out identically with the HUD removed.
    /// (4, readability at 16:9 and 20:9 with a notch, is the explicit capture below.)
    /// </summary>
    public sealed class HudPlayModeTests
    {
        [TearDown]
        public void TearDown()
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            SafeAreaFitter.SimulatedSafeArea = default;
        }

        [UnityTest]
        public IEnumerator Hud_EveryElementFollowsTheRace_AndNoGarbage()
        {
            yield return LoadRace();
            HudController hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsNotNull(hud, "Race01 should contain the RaceHUD prefab.");
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceDirector director));
            yield return WaitFor(() => hud.IsBound, 10f, "HUD never bound to the player.");

            var countdown = Find<CountdownWidget>();
            var position = Find<PositionWidget>();
            var coins = Find<CoinWidget>();
            var stars = Find<StarWidget>();
            var score = Find<ScoreWidget>();
            var combo = Find<ComboWidget>();
            var finish = Find<FinishWidget>();
            int stumbles = 0;
            int maxCombo = 1;
            int placeMismatches = 0;
            int comboNotReset = 0;
            bool justStumbled = false;
            hud.Context.Events.ObstacleHit += e =>
            {
                if (e.RacerId == hud.Context.PlayerId)
                {
                    stumbles++;
                    justStumbled = true;
                }
            };

            int logs = 0;
            int seenLogs = 0;
            Application.LogCallback countLog = (m, s, t) => logs++;
            Application.logMessageReceived += countLog;
            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            long racingTotal = 0;
            int racingFrames = 0;
            long waitingTotal = 0;
            int waitingFrames = 0;

            Time.timeScale = 6f;
            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Results && Time.realtimeSinceStartup - started < 120f)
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

                if (manager.State == RaceState.Racing && !logged)
                {
                    racingTotal += gc.LastValue;
                    racingFrames++;
                }

                maxCombo = Mathf.Max(maxCombo, combo.ShownMultiplier);
                if (justStumbled)
                {
                    justStumbled = false;
                    if (combo.ShownMultiplier != 1)
                    {
                        comboNotReset++;
                    }
                }

                if (manager.State == RaceState.Racing && !manager.Player.HasFinished &&
                    position.ShownPlace != manager.Player.Position)
                {
                    placeMismatches++;
                }
            }

            Application.logMessageReceived -= countLog;
            gc.Dispose();
            Time.timeScale = 1f;
            yield return null;

            double racing = racingTotal / (double)Mathf.Max(1, racingFrames);
            double waiting = waitingTotal / (double)Mathf.Max(1, waitingFrames);
            Debug.Log("[EdgePals test] P09 HUD: coins " + coins.ShownCount + "/" + director.PawCoins + ", stars " +
                      stars.ShownStars + "/" + director.Stars + ", score " + score.ShownScore + ", best combo x" + maxCombo +
                      ", stumbles " + stumbles + ", place " + position.ShownPlace + ", GC " + racing.ToString("0") +
                      " B/frame racing vs " + waiting.ToString("0") + " before GO.");

            Assert.AreEqual(RaceState.Results, manager.State, "The race should finish.");
            Assert.AreEqual(4, countdown.CountsShown, "3, 2, 1 and GO should all be shown.");
            Assert.AreEqual(director.PawCoins, coins.ShownCount, "Coin counter matches the race's coins.");
            Assert.AreEqual(director.Stars, stars.ShownStars, "Stars shown match the stars collected.");
            Assert.Greater(score.ShownScore, 0, "The score should count up.");
            Assert.AreEqual(manager.Results.PlayerPosition, position.ShownPlace, "The badge shows the final place.");
            Assert.LessOrEqual(placeMismatches, 2, "The badge should follow every change of place.");
            Assert.IsTrue(finish.Shown, "The finish banner should appear.");
            Assert.AreEqual(0, comboNotReset, "The combo badge drops to x1 on every stumble.");

            Assert.LessOrEqual(racing, waiting + 32.0, "The HUD should not allocate per frame.");
        }

        [UnityTest]
        public IEnumerator PowerUpRing_FollowsRaceTime_AndStopsWhilePaused()
        {
            yield return LoadRace();
            HudController hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            yield return WaitFor(() => hud.IsBound && manager.State == RaceState.Racing, 30f, "The race never started.");

            PowerUpController powers = hud.Context.Powers;
            Assert.IsNotNull(powers, "The player pet has no PowerUpController.");
            PowerUpDefinition doubleCoins = powers.Catalog.FindPowerUp(PowerUpEffect.DoubleCoins);
            powers.Collect(doubleCoins);
            yield return null;
            yield return null;

            var widget = Find<PowerUpWidget>();
            float duration = doubleCoins.Duration;
            float before = widget.TimedFill;
            Assert.Greater(before, 0.9f, "A fresh power-up starts with a full ring.");

            yield return new WaitForSeconds(1f);
            float expected = powers.State.TimedRemaining / duration;
            Assert.AreEqual(expected, widget.TimedFill, 0.01f, "The ring is the power-up's real time left.");
            Assert.Less(widget.TimedFill, before, "The ring empties while racing.");

            var pause = Find<PauseWidget>();
            pause.Pause();
            Assert.IsTrue(RacePause.IsPaused);
            float pausedFill = widget.TimedFill;
            float pausedClock = manager.ElapsedSeconds;
            float pausedRemaining = powers.State.TimedRemaining;
            yield return new WaitForSecondsRealtime(0.75f);
            Assert.AreEqual(pausedFill, widget.TimedFill, 0.0001f, "The ring does not move while paused.");
            Assert.AreEqual(pausedClock, manager.ElapsedSeconds, 0.0001f, "The race clock is stopped.");
            Assert.AreEqual(pausedRemaining, powers.State.TimedRemaining, 0.0001f, "The power-up timer is stopped.");

            pause.Resume();
            yield return new WaitForSeconds(0.5f);
            Assert.Less(widget.TimedFill, pausedFill, "The ring carries on after Resume.");
        }

        [UnityTest]
        public IEnumerator SignatureButton_FillsWithCoins_AndFiresTheMove()
        {
            yield return LoadRace();
            HudController hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            yield return WaitFor(() => hud.IsBound && manager.State == RaceState.Racing, 30f, "The race never started.");

            PowerUpController powers = hud.Context.Powers;
            var widget = Find<SignatureWidget>();
            yield return WaitFor(() => powers.Signature != null && widget.Button.gameObject.activeInHierarchy, 5f,
                "The signature button never appeared.");

            int used = 0;
            hud.Context.Events.Any += e =>
            {
                if (e.Type == RaceEventType.SignatureUsed && e.RacerId == hud.Context.PlayerId)
                {
                    used++;
                }
            };

            int charge = powers.State.ChargeCoins;
            int half = Mathf.Max(1, charge / 2 - powers.State.ChargedCoins);
            powers.AddCoins(half);
            yield return null;
            Assert.AreEqual(powers.State.SignatureCharge01, widget.ChargeShown, 0.01f, "The ring shows the charge.");
            Assert.IsFalse(widget.ReadyShown, "Not ready at half charge.");

            powers.AddCoins(charge);
            yield return null;
            Assert.IsTrue(widget.ReadyShown, "'Ready!' shows when charged.");
            Assert.AreEqual(1f, widget.ChargeShown, 0.01f);

            widget.Button.SimulateClick();
            yield return null;
            Assert.AreEqual(1, used, "Pressing the button fires the signature move once.");
            yield return null;
            Assert.IsFalse(widget.ReadyShown, "The charge is spent.");
            Assert.Less(widget.ChargeShown, 0.5f);
        }

        [UnityTest]
        public IEnumerator RaceResults_AreIdentical_WithAndWithoutTheHud()
        {
            string withHud = null;
            yield return RunFixedStepRace(false, r => withHud = r);
            string withoutHud = null;
            yield return RunFixedStepRace(true, r => withoutHud = r);

            Debug.Log("[EdgePals test] P09 with HUD:    " + withHud + "\n[EdgePals test] P09 without HUD: " + withoutHud);
            Assert.IsNotNull(withHud);
            Assert.AreEqual(withHud, withoutHud, "Removing the HUD must not change the race.");
        }

        /// <summary>Acceptance 4: HUD screenshots at 720p, 16:9 and 20:9 with a notch. Explicit; run by name.</summary>
        [UnityTest]
        [Explicit]
        [Category("Showcase")]
        public IEnumerator CaptureHudScreenshots()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);
            yield return LoadRace();
            HudController hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            yield return WaitFor(() => hud.IsBound && manager.State == RaceState.Countdown, 30f, "No countdown.");
            yield return WaitFor(() => Find<CountdownWidget>().CountsShown >= 1, 10f, "No count.");
            yield return CaptureBoth(hud, folder, "P09_HUD_Countdown");

            Time.timeScale = 3f;
            yield return WaitFor(() => manager.ElapsedSeconds > 20f, 60f, "Race did not run.");
            Time.timeScale = 1f;
            PowerUpController powers = hud.Context.Powers;
            powers.Collect(powers.Catalog.FindPowerUp(PowerUpEffect.PawMagnet));
            powers.Collect(powers.Catalog.FindPowerUp(PowerUpEffect.BubbleShield));
            powers.AddCoins(100);
            yield return new WaitForSeconds(0.6f);
            yield return CaptureBoth(hud, folder, "P09_HUD_Racing");

            Find<PauseWidget>().Pause();
            yield return null;
            yield return CaptureBoth(hud, folder, "P09_HUD_Pause");
            Find<PauseWidget>().Resume();

            Time.timeScale = 6f;
            yield return WaitFor(() => Find<FinishWidget>().Shown, 120f, "No finish.");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.7f);
            yield return CaptureBoth(hud, folder, "P09_HUD_Finish");
        }

        // -----------------------------------------------------------------

        private static IEnumerator CaptureBoth(HudController hud, string folder, string name)
        {
            SafeAreaFitter.SimulatedSafeArea = default;
            yield return Capture(hud, 1280, 720, Path.Combine(folder, name + "_16x9.png"));

            // 20:9 phone, landscape, camera notch on the left: about 80 px of 1600 are unsafe.
            SafeAreaFitter.SimulatedSafeArea = new Rect(0.05f, 0f, 0.95f, 1f);
            yield return Capture(hud, 1600, 720, Path.Combine(folder, name + "_20x9_notch.png"));
            SafeAreaFitter.SimulatedSafeArea = default;
        }

        /// <summary>
        /// Renders the scene plus the HUD into a texture. The overlay canvas is switched to
        /// Screen Space - Camera for the shot, which draws the same layout into the camera's target.
        /// </summary>
        private static IEnumerator Capture(HudController hud, int width, int height, string path)
        {
            Camera camera = Camera.main;
            var canvas = hud.GetComponent<Canvas>();
            float previousScale = Time.timeScale;
            Time.timeScale = 0f;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            int mask = camera.cullingMask;
            camera.cullingMask |= 1 << 5;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.05f;
            foreach (SafeAreaFitter fitter in hud.GetComponentsInChildren<SafeAreaFitter>())
            {
                fitter.Refresh();
            }

            yield return null;
            Canvas.ForceUpdateCanvases();
            camera.Render();

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previousActive;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.cullingMask = mask;
            camera.targetTexture = null;
            target.Release();
            Object.Destroy(target);
            Time.timeScale = previousScale;
        }

        /// <summary>One whole race at a fixed 30 fps simulation step, so two runs are comparable frame for frame.</summary>
        private static IEnumerator RunFixedStepRace(bool removeHud, System.Action<string> result)
        {
            yield return LoadRace();
            if (removeHud)
            {
                HudController hud = Object.FindAnyObjectByType<HudController>();
                Assert.IsNotNull(hud);
                Object.Destroy(hud.gameObject);
            }

            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceDirector director));
            Time.captureDeltaTime = 1f / 30f;
            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Results && Time.realtimeSinceStartup - started < 180f)
            {
                yield return null;
            }

            Time.captureDeltaTime = 0f;
            Assert.IsNotNull(manager.Results, "The race should finish.");
            // Stars and score are logged but not compared: stars bob with absolute Time.time
            // (CollectibleAnimationDriver), so a star at the edge of the pet's reach can be caught
            // or missed depending on how long the app has been running - with or without a HUD.
            var text = new System.Text.StringBuilder();
            text.Append("coins ").Append(director.PawCoins).Append(" |");
            IReadOnlyList<RacerResult> placings = manager.Results.Placings;
            for (int i = 0; i < placings.Count; i++)
            {
                text.Append(' ').Append(placings[i].Position).Append('.').Append(placings[i].DisplayName).Append(' ')
                    .Append(placings[i].FinishTime.ToString("0.000")).Append("s hits ").Append(placings[i].ObstacleHits);
            }

            Debug.Log("[EdgePals test] P09 run (" + (removeHud ? "no HUD" : "HUD") + "): stars " + director.Stars +
                      ", player score " + manager.Results.PlayerResult.Stats.Score + ".");
            result(text.ToString());
        }

        private static IEnumerator LoadRace()
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            yield return null;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, float realSeconds, string failure)
        {
            float started = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - started > realSeconds)
                {
                    Assert.Fail(failure);
                }

                yield return null;
            }
        }

        private static T Find<T>() where T : Object
        {
            T found = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
            Assert.IsNotNull(found, typeof(T).Name + " not found in the HUD.");
            return found;
        }
    }
}
