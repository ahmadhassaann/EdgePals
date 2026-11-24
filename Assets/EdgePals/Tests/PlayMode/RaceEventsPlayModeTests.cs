using System.Collections;
using System.Collections.Generic;
using System.Text;
using EdgePals.Core;
using EdgePals.Race;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// Runs the real Race01 scene end to end, twice, with no player input (the player's pet
    /// auto-runs and stumbles; the three AI pets race normally), and checks the race event
    /// stream: every racer identified, the expected event types present, the race lifecycle
    /// in order, AI behaviour identical across both runs, and per-frame GC during racing.
    /// </summary>
    public sealed class RaceEventsPlayModeTests
    {
        private const string SceneName = "Race01";
        private const float TimeScale = 4f;
        private const float TimeoutRealSeconds = 150f;

        private sealed class Recording
        {
            public readonly List<RaceEventData> Events = new List<RaceEventData>(20000);
            public int RacingFrames;
            public int AllocatingFrames;
            public long MaxAllocation;
            public int WaitingFrames;
            public int WaitingAllocatingFrames;
            public long WaitingTotal;
            public long RacingTotal;
            public bool ReachedResults;

            // P06: frames near a gateway (the world blend) against the rest of the race.
            public int Gateways;
            public int GatewayFrames;
            public long GatewayTotal;
            public int OutsideFrames;
            public long OutsideTotal;
            public long BlendMaxNs;
        }

        private Recording _active;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Race01_RaisesIdentifiedEvents_AndReplaysIdentically()
        {
            var first = new Recording();
            yield return RunRace(first);

            var second = new Recording();
            yield return RunRace(second);

            Assert.IsTrue(first.ReachedResults, "First race did not reach Results within the timeout.");
            Assert.IsTrue(second.ReachedResults, "Second race did not reach Results within the timeout.");

            CheckStream(first);

            for (int racerId = 1; racerId <= 3; racerId++)
            {
                string a = DescribeActions(first, racerId);
                string b = DescribeActions(second, racerId);
                Assert.AreEqual(a, b, "AI racer " + racerId + " behaved differently between two identical runs.");
            }

            Assert.AreEqual(DescribeFinishes(first), DescribeFinishes(second), "Finishing order differed between runs.");

            // P06: worlds change smoothly, cheaply, and announce themselves once per gateway.
            Assert.AreEqual(2, first.Gateways, "Race01 should play Sunny Splash (two gateways).");
            double gatewayAverage = first.GatewayTotal / (double)Mathf.Max(1, first.GatewayFrames);
            double outsideAverage = first.OutsideTotal / (double)Mathf.Max(1, first.OutsideFrames);
            Debug.Log("[EdgePals test] World blend: worst " + (first.BlendMaxNs / 1000.0).ToString("0.0") + " us per frame; GC " +
                      gatewayAverage.ToString("0") + " B/frame at gateways (" + first.GatewayFrames + " frames) vs " +
                      outsideAverage.ToString("0") + " B/frame elsewhere.");
            Assert.Greater(first.GatewayFrames, 0, "No frames were measured at a gateway.");
            Assert.Less(first.BlendMaxNs, 2000000L, "The world blend took more than 2 ms in a frame.");
            Assert.LessOrEqual(gatewayAverage, outsideAverage + 16.0, "Crossing a gateway allocates.");

            Debug.Log("[EdgePals test] GC during racing: " + first.AllocatingFrames + " of " + first.RacingFrames +
                      " frames allocated (max " + first.MaxAllocation + " B, avg " +
                      (first.RacingTotal / Mathf.Max(1, first.RacingFrames)) + " B). Baseline before GO: " +
                      first.WaitingAllocatingFrames + " of " + first.WaitingFrames + " frames (avg " +
                      (first.WaitingTotal / Mathf.Max(1, first.WaitingFrames)) + " B). Finishes: " + DescribeFinishes(first));
        }

        /// <summary>
        /// P05: every power-up and the signature move, given to the player mid-race in turn, with
        /// their visuals live (trail, shield, magnet pulling coins, springs, coin tint, speed
        /// lines). Counts frames that allocate managed memory while each one is active.
        /// </summary>
        [UnityTest]
        public IEnumerator Race01_PowerUps_RunWithoutPerFrameAllocations()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager), "Race01 has no RaceManager.");

            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Racing && Time.realtimeSinceStartup - started < 30f)
            {
                yield return null;
            }

            Assert.AreEqual(RaceState.Racing, manager.State, "The race never started.");
            var powers = manager.Player.GetComponent<EdgePals.PowerUps.PowerUpController>();
            Assert.IsNotNull(powers, "The player pet has no PowerUpController.");
            Assert.IsNotNull(powers.Catalog, "The player's PowerUpController has no catalog.");
            Assert.IsNotNull(powers.Signature, "The player pet's signature move was not found in the catalog.");

            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            // The batch-mode Editor and test runner allocate a few hundred bytes every frame on
            // their own, so the measure is the same as the earlier modules': the average per frame
            // with each effect live, against the same racing frames with nothing active. Code that
            // allocated per frame (even one boxed value, ~20 B) would lift every frame's figure.
            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            var averages = new List<double>();
            var labels = new List<string> { "baseline" };
            averages.Add(0);
            yield return MeasureAverage(gc, manager, averages, 0);

            for (int step = 0; step <= powers.Catalog.PowerUps.Count; step++)
            {
                if (step < powers.Catalog.PowerUps.Count)
                {
                    EdgePals.PowerUps.PowerUpDefinition definition = powers.Catalog.PowerUps[step];
                    powers.Collect(definition);
                    labels.Add(definition.PowerUpId);
                }
                else
                {
                    powers.AddCoins(powers.State.ChargeCoins);
                    Assert.IsTrue(powers.TryUseSignature(), "A fully charged signature move did not fire.");
                    labels.Add(powers.Signature.MoveId);
                }

                // Skip the frame of the grant itself (one-off event fan-out), then measure the effect running.
                yield return null;
                averages.Add(0);
                yield return MeasureAverage(gc, manager, averages, averages.Count - 1);
            }

            gc.Dispose();

            var report = new StringBuilder("[EdgePals test] P05 power-up GC, median bytes per frame:");
            for (int i = 0; i < averages.Count; i++)
            {
                report.Append(' ').Append(labels[i]).Append('=').Append(averages[i].ToString("0"));
            }

            Debug.Log(report.ToString());
            for (int i = 1; i < averages.Count; i++)
            {
                Assert.LessOrEqual(averages[i], averages[0] + 16.0, labels[i] + " allocates every frame. " + report);
            }
        }

        /// <summary>
        /// The median bytes allocated per frame over 60 frames. A real per-frame allocation lifts
        /// every frame (and so the median); a single one-off allocation in the window (a log
        /// line, first-time setup) does not, so it cannot fail the test by chance.
        /// </summary>
        private static IEnumerator MeasureAverage(ProfilerRecorder gc, RaceManager manager, List<double> averages, int index)
        {
            var frames = new List<long>(60);
            for (int i = 0; i < 60 && manager.State == RaceState.Racing; i++)
            {
                yield return null;
                if (gc.Valid)
                {
                    frames.Add(gc.LastValue);
                }
            }

            frames.Sort();
            averages[index] = frames.Count > 0 ? frames[frames.Count / 2] : 0;
        }

        private IEnumerator RunRace(Recording recording)
        {
            _active = recording;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            SceneManager.sceneLoaded -= HandleSceneLoaded;

            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager), "Race01 has no RaceManager.");

            Time.timeScale = TimeScale;
            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            ProfilerRecorder blend = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "EdgePals.WorldBlender");
            ServiceLocator.TryGet(out EdgePals.Gameplay.RaceDirector director);
            IReadOnlyList<EdgePals.Gameplay.WorldTransition> transitions = null;
            float started = Time.realtimeSinceStartup;
            int warmupFrames = 30;

            while (manager != null && manager.State != RaceState.Results &&
                   Time.realtimeSinceStartup - started < TimeoutRealSeconds)
            {
                yield return null;

                // Baseline: the scene is loaded and running but no pet moves yet. Whatever
                // allocates here is the Editor and test runner, not race code.
                if ((manager.State == RaceState.Waiting || manager.State == RaceState.Countdown) && gc.Valid)
                {
                    recording.WaitingFrames++;
                    recording.WaitingTotal += gc.LastValue;
                    if (gc.LastValue > 0)
                    {
                        recording.WaitingAllocatingFrames++;
                    }
                }

                if (manager.State == RaceState.Racing && gc.Valid)
                {
                    if (warmupFrames > 0)
                    {
                        warmupFrames--;
                        continue;
                    }

                    // The plan exists once the director has started; read it once.
                    if (transitions == null && director != null && director.Plan != null)
                    {
                        transitions = director.Plan.WorldTransitions;
                        recording.Gateways = transitions.Count;
                    }

                    recording.RacingFrames++;
                    long allocated = gc.LastValue;

                    if (blend.Valid && blend.LastValue > recording.BlendMaxNs)
                    {
                        recording.BlendMaxNs = blend.LastValue;
                    }

                    if (IsNearGateway(transitions, manager.Player))
                    {
                        recording.GatewayFrames++;
                        recording.GatewayTotal += allocated;
                    }
                    else
                    {
                        recording.OutsideFrames++;
                        recording.OutsideTotal += allocated;
                    }
                    recording.RacingTotal += allocated;
                    if (allocated > 0)
                    {
                        recording.AllocatingFrames++;
                        if (allocated > recording.MaxAllocation)
                        {
                            recording.MaxAllocation = allocated;
                        }
                    }
                }
            }

            gc.Dispose();
            blend.Dispose();
            recording.ReachedResults = manager != null && manager.State == RaceState.Results;
            Time.timeScale = 1f;
        }

        /// <summary>Within 10 m of a gateway: the camera trails the pet, so this covers the whole blend.</summary>
        private static bool IsNearGateway(IReadOnlyList<EdgePals.Gameplay.WorldTransition> transitions, RaceParticipant player)
        {
            if (transitions == null || player == null)
            {
                return false;
            }

            float distance = player.DistanceTravelled;
            for (int i = 0; i < transitions.Count; i++)
            {
                if (distance >= transitions[i].StartDistance - 10f && distance <= transitions[i].EndDistance + 10f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Subscribes before any Start runs, so RacerSpawned is not missed.</summary>
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (ServiceLocator.TryGet(out RaceEvents events))
            {
                Recording target = _active;
                events.Any += data => target.Events.Add(data);
            }
        }

        private static void CheckStream(Recording recording)
        {
            List<RaceEventData> events = recording.Events;
            var spawned = new HashSet<int>();
            var samples = new int[4];
            var cleared = new int[4];
            var finishes = new HashSet<int>();
            var places = new HashSet<int>();
            var states = new List<RaceState>();
            int jumpsByAi = 0;
            int playerSpawns = 0;
            int bubblesByAi = 0;
            int lastWorldLeg = 0;
            int worldChanges = 0;

            foreach (RaceEventData e in events)
            {
                if (e.Type == RaceEventType.RaceStateChanged)
                {
                    Assert.AreEqual(-1, e.RacerId, "Race-wide events use racer id -1.");
                    states.Add((RaceState)e.ValueA);
                    continue;
                }

                Assert.That(e.RacerId, Is.InRange(0, 3), "Event " + e.Type + " has an invalid racer id.");

                switch (e.Type)
                {
                    case RaceEventType.RacerSpawned:
                        spawned.Add(e.RacerId);
                        if (e.ValueA == 1)
                        {
                            playerSpawns++;
                            Assert.AreEqual(0, e.RacerId, "The player should be racer 0.");
                        }

                        break;
                    case RaceEventType.PositionSample:
                        samples[e.RacerId]++;
                        Assert.That(e.ValueF, Is.InRange(0f, 1f), "Progress out of range.");
                        break;
                    case RaceEventType.ObstacleCleared:
                        cleared[e.RacerId]++;
                        break;
                    case RaceEventType.Jumped:
                        if (e.RacerId != 0)
                        {
                            jumpsByAi++;
                        }

                        break;
                    case RaceEventType.PowerUpCollected:
                        Assert.GreaterOrEqual(e.ValueA, 0, "PowerUpCollected must carry a catalog index.");
                        if (e.RacerId != 0)
                        {
                            bubblesByAi++;
                        }

                        break;
                    case RaceEventType.WorldChanged:
                        worldChanges++;
                        Assert.AreEqual(0, e.RacerId, "WorldChanged is stamped with the player.");
                        Assert.AreEqual(lastWorldLeg + 1, e.ValueA, "Worlds must change in leg order, once each.");
                        lastWorldLeg = e.ValueA;
                        break;
                    case RaceEventType.RacerFinished:
                        Assert.IsTrue(finishes.Add(e.RacerId), "Racer " + e.RacerId + " finished twice.");
                        Assert.IsTrue(places.Add(e.ValueA), "Two racers took place " + e.ValueA + ".");
                        Assert.Greater(e.ValueF, 0f, "Finish time must be positive.");
                        break;
                }
            }

            Assert.AreEqual(4, spawned.Count, "Expected four racers to spawn.");
            Assert.AreEqual(1, playerSpawns, "Expected exactly one player-controlled racer.");
            Assert.Greater(jumpsByAi, 0, "The AI racers never jumped.");
            Assert.Greater(finishes.Count, 0, "Nobody finished.");
            Assert.Greater(bubblesByAi, 0, "No rival ever popped a power-up bubble.");
            Assert.AreEqual(2, worldChanges, "WorldChanged must fire exactly once per gateway (Sunny Splash has two).");

            for (int i = 0; i < 4; i++)
            {
                Assert.Greater(samples[i], 0, "Racer " + i + " published no position samples.");
            }

            int racersClearing = 0;
            for (int i = 0; i < 4; i++)
            {
                if (cleared[i] > 0)
                {
                    racersClearing++;
                }
            }

            Assert.GreaterOrEqual(racersClearing, 3, "Too few racers cleared obstacle rows.");

            CollectionAssert.IsSubsetOf(
                new[] { RaceState.Countdown, RaceState.Racing, RaceState.RaceComplete, RaceState.Results },
                states, "Race lifecycle states missing.");
            Assert.Less(states.IndexOf(RaceState.Countdown), states.IndexOf(RaceState.Racing));
            Assert.Less(states.IndexOf(RaceState.Racing), states.IndexOf(RaceState.Results));
        }

        /// <summary>One AI racer's decisions, independent of frame timing.</summary>
        private static string DescribeActions(Recording recording, int racerId)
        {
            var builder = new StringBuilder();
            foreach (RaceEventData e in recording.Events)
            {
                if (e.RacerId != racerId)
                {
                    continue;
                }

                switch (e.Type)
                {
                    case RaceEventType.LaneChanged:
                        builder.Append("L").Append(e.ValueA).Append(' ');
                        break;
                    case RaceEventType.Jumped:
                        builder.Append("J ");
                        break;
                    case RaceEventType.Slid:
                        builder.Append("S ");
                        break;
                    case RaceEventType.ObstacleHit:
                        builder.Append("H").Append(e.ValueA).Append(' ');
                        break;
                    case RaceEventType.ObstacleCleared:
                        builder.Append("C").Append(e.ValueB).Append(' ');
                        break;
                }
            }

            return builder.ToString();
        }

        private static string DescribeFinishes(Recording recording)
        {
            var builder = new StringBuilder();
            foreach (RaceEventData e in recording.Events)
            {
                if (e.Type == RaceEventType.RacerFinished)
                {
                    builder.Append("racer ").Append(e.RacerId).Append("=").Append(e.ValueA).Append(' ');
                }
            }

            return builder.ToString();
        }
    }
}
