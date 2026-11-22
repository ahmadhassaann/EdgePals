using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using EdgePals.Edge.Experiments;
using EdgePals.Edge.Simulation;
using EdgePals.Race;
using NUnit.Framework;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P14 SIMULATED edge layer: normalisation, the Adaptive score on hand-computed cases, each
    /// strategy's fallback, the task generator, recordings, and experiments on the recorded
    /// default workload - reproducible to the byte, Adaptive vs Cloud-Only, the weight sweep
    /// shifting node choices, and honest labels.
    /// </summary>
    public sealed class EdgeSimulationTests
    {
        private static NodeObservation Node(bool up, float latency, float load, float bandwidth, float estimate, float baseLatency = 0f)
        {
            return new NodeObservation
            {
                Available = up, LatencyMs = latency, Load = load, BandwidthMbps = bandwidth, EstimatedResponseMs = estimate,
                BaseLatencyMs = baseLatency
            };
        }

        private static readonly EdgeTask Task = new EdgeTask { DeadlineMs = 100f, PayloadBytes = 64, ComputeMs = 2f };

        [Test]
        public void Normalization_IsMinMax_EqualValuesGiveZero()
        {
            Assert.AreEqual(0f, EdgeNormalization.MinMax(10f, 10f, 30f));
            Assert.AreEqual(0.5f, EdgeNormalization.MinMax(20f, 10f, 30f), 1e-6f);
            Assert.AreEqual(1f, EdgeNormalization.MinMax(30f, 10f, 30f));
            Assert.AreEqual(0f, EdgeNormalization.MinMax(7f, 7f, 7f), "No spread: no node is better on this value.");
        }

        [Test]
        public void Adaptive_HandComputedScores_LowestValidWins()
        {
            // Latency 0/20/40/100, load 0.5/0.2/0.8/0.1, bandwidth 1000/50/80/100.
            var nodes = new[]
            {
                Node(true, 0f, 0.5f, 1000f, 30f), Node(true, 20f, 0.2f, 50f, 40f), Node(true, 40f, 0.8f, 80f, 60f), Node(true, 100f, 0.1f, 100f, 110f)
            };
            var adaptive = new AdaptiveStrategy(0.5f, 0.3f, 0.2f);
            EdgeDecision d = adaptive.Choose(Task, nodes);
            // Local: 0.5*0 + 0.3*(0.4/0.7) + 0.2*(1-1) = 0.171429
            Assert.AreEqual(0.3f * (0.4f / 0.7f), d.ScoreLocal, 1e-4f);
            // Edge1: 0.5*0.2 + 0.3*(0.1/0.7) + 0.2*(1-0) = 0.342857
            Assert.AreEqual(0.1f + 0.3f * (0.1f / 0.7f) + 0.2f, d.ScoreEdge1, 1e-4f);
            // Cloud: 0.5*1 + 0 + 0.2*(1-50/950) = 0.689474 - and it would miss the deadline anyway.
            Assert.AreEqual(0.5f + 0.2f * (1f - 50f / 950f), d.ScoreCloud, 1e-4f);
            Assert.AreEqual(EdgeNodeKind.Local, d.Node);
            Assert.IsFalse(d.DeadlineRisk);

            // The phone is now too slow for the deadline: the best VALID node wins instead.
            nodes[0].EstimatedResponseMs = 150f;
            d = adaptive.Choose(Task, nodes);
            Assert.AreEqual(EdgeNodeKind.Edge1, d.Node);

            // Nothing can make it: lowest score anyway, flagged as a deadline risk.
            for (int i = 0; i < nodes.Length; i++)
            {
                nodes[i].EstimatedResponseMs = 500f;
            }

            d = adaptive.Choose(Task, nodes);
            Assert.AreEqual(EdgeNodeKind.Local, d.Node);
            Assert.IsTrue(d.DeadlineRisk);

            // Unavailable nodes are not scored.
            nodes[0].Available = false;
            d = adaptive.Choose(Task, nodes);
            Assert.IsTrue(float.IsNaN(d.ScoreLocal));
            Assert.AreNotEqual(EdgeNodeKind.Local, d.Node);
        }

        [Test]
        public void Strategies_PickAndFallBackAsDescribed()
        {
            var nodes = new[]
            {
                Node(true, 0f, 0.3f, 1000f, 20f), Node(true, 16f, 0.9f, 50f, 50f, 16f), Node(true, 28f, 0.2f, 80f, 60f, 28f), Node(true, 90f, 0.2f, 100f, 100f, 90f)
            };
            Assert.AreEqual(EdgeNodeKind.Cloud, new CloudOnlyStrategy().Choose(Task, nodes).Node);
            Assert.AreEqual(EdgeNodeKind.Edge1, new NearestEdgeStrategy().Choose(Task, nodes).Node, "Lowest base latency.");
            Assert.AreEqual(EdgeNodeKind.Edge2, new LoadBasedStrategy().Choose(Task, nodes).Node, "Lowest load.");

            nodes[1].Available = false;
            Assert.AreEqual(EdgeNodeKind.Edge2, new NearestEdgeStrategy().Choose(Task, nodes).Node, "Nearest down: the other edge.");
            Assert.AreEqual(EdgeNodeKind.Edge2, new LoadBasedStrategy().Choose(Task, nodes).Node);
            nodes[2].Available = false;
            Assert.AreEqual(EdgeNodeKind.Cloud, new NearestEdgeStrategy().Choose(Task, nodes).Node, "Both edges down: the cloud.");
            Assert.AreEqual(EdgeNodeKind.Cloud, new LoadBasedStrategy().Choose(Task, nodes).Node);
        }

        [Test]
        public void TaskGenerator_MapsEvents_RateLimitsPositions_NoDrops()
        {
            var settings = ScriptableObject.CreateInstance<EdgeTaskSettings>();
            settings.positionUpdateHz = 5f;
            var generator = new TaskGenerator(settings, 64);
            for (int i = 0; i < 20; i++)
            {
                generator.Feed(new RaceEventData(RaceEventType.PositionSample, 1, i * 0.1f, i, 1, 9f)); // 10 Hz in
            }

            Assert.AreEqual(10, generator.Pending, "10 Hz samples become 5 Hz position updates.");
            Assert.IsTrue(generator.Feed(new RaceEventData(RaceEventType.Jumped, 1, 2f, 20f, 1, 9f)));
            Assert.IsTrue(generator.Feed(new RaceEventData(RaceEventType.RacerFinished, 1, 2f, 20f, 1, 9f, 1)));
            Assert.IsFalse(generator.Feed(new RaceEventData(RaceEventType.RacerSpawned, 1, 0f, 0f, 1, 0f)), "No task for spawning.");
            Assert.IsFalse(generator.Feed(new RaceEventData(RaceEventType.NetworkRtt, 1, 0f, 0f, 0, 0f, 40)), "REAL RTT is data, not a task.");
            int finish = 0;
            while (generator.TryTake(out EdgeTask task))
            {
                finish += task.Type == EdgeTaskType.FinishSync ? 1 : 0;
                Assert.AreEqual(settings.For(task.Type).deadlineMs, task.DeadlineMs);
            }

            Assert.AreEqual(1, finish);
            Assert.AreEqual(0, generator.Dropped);
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void Recording_RoundTripsEveryField()
        {
            var events = new List<RaceEventData>
            {
                new RaceEventData(RaceEventType.ObstacleHit, 2, 12.5f, 140.25f, 1, 9.5f, 3, -7, 0.75f),
                new RaceEventData(RaceEventType.RaceStateChanged, -1, 0f, 0f, 0, 0f, 2, 1)
            };
            using (var stream = new MemoryStream())
            {
                RaceEventRecording.Write(stream, "test", events);
                List<RaceEventData> back = RaceEventRecording.Read(stream.ToArray(), out string label);
                Assert.AreEqual("test", label);
                Assert.AreEqual(2, back.Count);
                Assert.AreEqual(events[0].Type, back[0].Type);
                Assert.AreEqual(2, back[0].RacerId);
                Assert.AreEqual(140.25f, back[0].Distance);
                Assert.AreEqual(-7, back[0].ValueB);
                Assert.AreEqual(0.75f, back[0].ValueF);
                Assert.AreEqual(-1, back[1].RacerId);
            }
        }

        // -----------------------------------------------------------------
        // Experiments on the recorded default workload
        // -----------------------------------------------------------------

        private static ExperimentDefinition Small(int[] seeds, StrategyKind[] strategies)
        {
            var defaults = UnityEditor.AssetDatabase.LoadAssetAtPath<ExperimentDefinition>("Assets/EdgePals/Data/Edge/Experiment_default.asset");
            Assert.IsNotNull(defaults, "Build the default edge assets first (Tools > EdgePals > Edge > Build Default Edge Assets).");
            Assert.Greater(defaults.recordings.Count, 0, "Record the default workload first (PlayMode EdgePlayModeTests.RecordDefaultWorkload).");
            var small = ScriptableObject.CreateInstance<ExperimentDefinition>();
            small.experimentName = "test";
            small.environment = defaults.environment;
            small.tasks = defaults.tasks;
            small.weights = defaults.weights;
            small.seeds = seeds;
            small.strategies = strategies;
            small.recordings = new List<TextAsset> { defaults.recordings[0] };
            small.weightSweep = new List<WeightSet>();
            return small;
        }

        private static string Hash(string path)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return System.BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
            }
        }

        [Test]
        public void Experiment_SameSeed_ByteIdenticalCsv_DifferentSeedDiffers()
        {
            string root = Path.Combine(Application.temporaryCachePath, "edge_det");
            ExperimentDefinition a = Small(new[] { 7 }, new[] { StrategyKind.Adaptive, StrategyKind.LoadBased });
            ExperimentRunner.Run(a, Path.Combine(root, "a"));
            ExperimentRunner.Run(a, Path.Combine(root, "b"));
            ExperimentDefinition c = Small(new[] { 8 }, new[] { StrategyKind.Adaptive, StrategyKind.LoadBased });
            ExperimentRunner.Run(c, Path.Combine(root, "c"));
            try
            {
                foreach (string file in new[] { "tasks.csv", "summary.csv", "summary.txt", "config.json" })
                {
                    Assert.AreEqual(Hash(Path.Combine(root, "a", file)), Hash(Path.Combine(root, "b", file)), file + " is not reproducible.");
                }

                Assert.AreNotEqual(Hash(Path.Combine(root, "a", "tasks.csv")), Hash(Path.Combine(root, "c", "tasks.csv")), "The seed matters.");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void Experiment_AdaptiveBeatsCloudOnly_WeightsShiftNodeChoices_LabelsAreHonest()
        {
            string root = Path.Combine(Application.temporaryCachePath, "edge_cmp");
            ExperimentDefinition d = Small(new[] { 1, 2 }, new[] { StrategyKind.CloudOnly, StrategyKind.NearestEdge, StrategyKind.LoadBased, StrategyKind.Adaptive });
            d.weightSweep = new List<WeightSet>
            {
                new WeightSet { alpha = 0.8f, beta = 0.1f, gamma = 0.1f },
                new WeightSet { alpha = 0.1f, beta = 0.8f, gamma = 0.1f }
            };
            d.sweepFirstSeedOnly = false;
            try
            {
                ExperimentResult result = ExperimentRunner.Run(d, root);
                StrategySummary cloud = result.Overall.Find(s => s.Strategy == StrategyKind.CloudOnly);
                StrategySummary adaptive = result.Overall.Find(s => s.Strategy == StrategyKind.Adaptive);
                StrategySummary latencyHeavy = result.Overall[result.Overall.Count - 2];
                StrategySummary loadHeavy = result.Overall[result.Overall.Count - 1];
                Debug.Log("[EdgePals test] P14 SIMULATED: CloudOnly mean " + cloud.Mean.ToString("0.0") + " ms, miss " + cloud.MissPercent.ToString("0.0") +
                          "%; Adaptive mean " + adaptive.Mean.ToString("0.0") + " ms, miss " + adaptive.MissPercent.ToString("0.0") + "%. Local share: latency-heavy " +
                          latencyHeavy.Share(EdgeNodeKind.Local).ToString("0.00") + " vs load-heavy " + loadHeavy.Share(EdgeNodeKind.Local).ToString("0.00") +
                          "; Edge2 share " + latencyHeavy.Share(EdgeNodeKind.Edge2).ToString("0.00") + " vs " + loadHeavy.Share(EdgeNodeKind.Edge2).ToString("0.00"));
                Assert.Less(adaptive.Mean, cloud.Mean, "Adaptive beats Cloud-Only on mean response in the default profile.");
                Assert.AreEqual(1.0, cloud.Share(EdgeNodeKind.Cloud), 1e-9, "Cloud-Only only uses the cloud.");

                // Weighting latency favours the phone (no network); weighting load moves work off it.
                Assert.Greater(latencyHeavy.Share(EdgeNodeKind.Local), loadHeavy.Share(EdgeNodeKind.Local));

                // Honest labels: every simulated column is sim_ (or a decision input), nothing claims real offloading.
                string header;
                using (var reader = new StreamReader(Path.Combine(root, "tasks.csv")))
                {
                    header = reader.ReadLine();
                }
                StringAssert.Contains("sim_response_ms", header);
                StringAssert.Contains("real_rtt_ms", header);
                string text = File.ReadAllText(Path.Combine(root, "summary.txt"));
                StringAssert.Contains("SIMULATED", text);
                StringAssert.Contains("no task was sent to any server", text);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
