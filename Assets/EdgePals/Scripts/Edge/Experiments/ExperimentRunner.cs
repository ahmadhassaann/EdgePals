using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EdgePals.Edge.Simulation;
using EdgePals.Race;

namespace EdgePals.Edge.Experiments
{
    /// <summary>Aggregated numbers for one strategy (and weight setting), over some runs.</summary>
    public sealed class StrategySummary
    {
        public string Scope = "all";
        public StrategyKind Strategy;
        public string Weights = string.Empty;
        public int Seed = -1;
        public readonly List<float> Responses = new List<float>(4096);
        public int Misses;
        public int Risks;
        public readonly int[] NodeCounts = new int[EdgeEnvironmentProfile.NodeCount];
        public double RaceSeconds;
        public double BatteryMilliJoules;

        public int Tasks => Responses.Count;

        public double Mean
        {
            get
            {
                double sum = 0;
                for (int i = 0; i < Responses.Count; i++)
                {
                    sum += Responses[i];
                }

                return Responses.Count > 0 ? sum / Responses.Count : 0;
            }
        }

        public double Percentile(double p)
        {
            if (Responses.Count == 0)
            {
                return 0;
            }

            var sorted = new List<float>(Responses);
            sorted.Sort();
            int index = (int)Math.Ceiling(p * sorted.Count) - 1;
            return sorted[Math.Max(0, Math.Min(sorted.Count - 1, index))];
        }

        public double MissPercent => Tasks > 0 ? 100.0 * Misses / Tasks : 0;

        public double Share(EdgeNodeKind node) => Tasks > 0 ? (double)NodeCounts[(int)node] / Tasks : 0;

        /// <summary>Tasks answered within their deadline per second of race time.</summary>
        public double Throughput => RaceSeconds > 0 ? (Tasks - Misses) / RaceSeconds : 0;
    }

    /// <summary>What a run produced.</summary>
    public sealed class ExperimentResult
    {
        public string Folder;
        public int TaskRows;
        public readonly List<StrategySummary> Overall = new List<StrategySummary>();
        public readonly List<StrategySummary> PerSeed = new List<StrategySummary>();
    }

    /// <summary>
    /// Runs an experiment (P14 EXPERIMENT DATA): for every recording, seed and strategy (plus
    /// the Adaptive weight sweep) it replays the recorded REAL event stream through the task
    /// generator into a fresh SIMULATED environment with that seed, lets the strategy pick a
    /// node for each task, simulates the outcome and logs it. Identical inputs give
    /// byte-identical files (fixed formatting, invariant culture, no timestamps inside).
    /// </summary>
    public static class ExperimentRunner
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static ExperimentResult Run(ExperimentDefinition definition, string folder)
        {
            if (definition == null || definition.environment == null || definition.tasks == null)
            {
                throw new ArgumentException("The experiment needs an environment profile and task settings.");
            }

            Directory.CreateDirectory(folder);
            var result = new ExperimentResult { Folder = folder };
            var recordings = new List<KeyValuePair<string, List<RaceEventData>>>();
            foreach (UnityEngine.TextAsset asset in definition.recordings)
            {
                if (asset != null)
                {
                    List<RaceEventData> events = RaceEventRecording.Read(asset.bytes, out string label);
                    recordings.Add(new KeyValuePair<string, List<RaceEventData>>(string.IsNullOrEmpty(label) ? asset.name : label, events));
                }
            }

            if (recordings.Count == 0)
            {
                throw new ArgumentException("The experiment has no recorded races.");
            }

            var runs = new List<KeyValuePair<StrategyKind, WeightSet>>();
            int mainRuns = definition.strategies.Length;
            WeightSet main = definition.weights != null
                ? new WeightSet { alpha = definition.weights.alpha, beta = definition.weights.beta, gamma = definition.weights.gamma }
                : new WeightSet { alpha = 0.5f, beta = 0.3f, gamma = 0.2f };
            foreach (StrategyKind kind in definition.strategies)
            {
                runs.Add(new KeyValuePair<StrategyKind, WeightSet>(kind, main));
            }

            foreach (WeightSet sweep in definition.weightSweep)
            {
                runs.Add(new KeyValuePair<StrategyKind, WeightSet>(StrategyKind.Adaptive, sweep));
            }

            using (var tasks = new StreamWriter(Path.Combine(folder, "tasks.csv"), false, new UTF8Encoding(false)) { NewLine = "\n" })
            {
                tasks.WriteLine("recording,strategy,weights,seed,task_id,task_type,racer_id,created_ms,payload_bytes,deadline_ms,node," +
                                "sim_node_available,sim_latency_ms,sim_bandwidth_mbps,sim_load,sim_upload_ms,sim_queue_wait_ms,sim_processing_ms," +
                                "sim_response_ms,sim_deadline_met,sim_deadline_risk,sim_battery_mj,score_local,score_edge1,score_edge2,score_cloud," +
                                "real_rtt_ms");
                for (int runIndex = 0; runIndex < runs.Count; runIndex++)
                {
                    KeyValuePair<StrategyKind, WeightSet> run = runs[runIndex];
                    bool sweep = runIndex >= mainRuns;
                    string weightLabel = run.Key == StrategyKind.Adaptive ? run.Value.Label : "-";
                    var overall = new StrategySummary { Strategy = run.Key, Weights = weightLabel };
                    for (int s = 0; s < definition.seeds.Length && (!sweep || !definition.sweepFirstSeedOnly || s == 0); s++)
                    {
                        int seed = definition.seeds[s];
                        var perSeed = new StrategySummary { Scope = "seed", Strategy = run.Key, Weights = weightLabel, Seed = seed };
                        for (int r = 0; r < recordings.Count; r++)
                        {
                            result.TaskRows += RunOne(recordings[r].Key, recordings[r].Value, SeedUtilityCombine(seed, r), seed, run.Key, run.Value,
                                definition, tasks, overall, perSeed);
                        }

                        result.PerSeed.Add(perSeed);
                    }

                    result.Overall.Add(overall);
                }
            }

            ExperimentWriter.WriteSummary(Path.Combine(folder, "summary.csv"), result);
            ExperimentWriter.WriteExplanation(Path.Combine(folder, "summary.txt"), result, definition);
            ExperimentWriter.WriteConfig(Path.Combine(folder, "config.json"), definition, recordings);
            return result;
        }

        private static int SeedUtilityCombine(int seed, int recording)
        {
            return EdgePals.Utilities.SeedUtility.Combine(seed, recording, 104729);
        }

        /// <summary>One strategy, one seed, one recording. Returns the number of tasks.</summary>
        public static int RunOne(string label, List<RaceEventData> events, int environmentSeed, int seed, StrategyKind kind, WeightSet weights,
            ExperimentDefinition definition, TextWriter csv, StrategySummary overall, StrategySummary perSeed)
        {
            var environment = new EdgeEnvironment(definition.environment, environmentSeed);
            var generator = new TaskGenerator(definition.tasks, 4096);
            ISelectionStrategy strategy = Strategies.Create(kind, weights.alpha, weights.beta, weights.gamma);
            var observations = new NodeObservation[EdgeEnvironmentProfile.NodeCount];
            var realRtt = new int[TaskGenerator.MaxRacers];
            for (int i = 0; i < realRtt.Length; i++)
            {
                realRtt[i] = -1;
            }

            var row = new StringBuilder(256);
            string weightLabel = kind == StrategyKind.Adaptive ? weights.Label : "-";
            string kindName = kind.ToString();
            int count = 0;
            double lastMs = 0;
            foreach (RaceEventData e in events)
            {
                if (e.Type == RaceEventType.NetworkRtt && e.RacerId >= 0)
                {
                    // REAL measured round trip (P11 online), kept apart from the simulated numbers.
                    realRtt[e.RacerId % realRtt.Length] = e.ValueA;
                }

                generator.Feed(e);
                while (generator.TryTake(out EdgeTask task))
                {
                    double now = task.CreatedMs;
                    lastMs = Math.Max(lastMs, now);
                    environment.AdvanceTo(now);
                    for (int n = 0; n < observations.Length; n++)
                    {
                        observations[n] = environment.Observe((EdgeNodeKind)n, task, now);
                    }

                    EdgeDecision decision = strategy.Choose(task, observations);
                    EdgeOutcome outcome = environment.Execute(decision.Node, task, now);
                    Add(overall, outcome, decision);
                    Add(perSeed, outcome, decision);
                    int real = task.RacerId >= 0 ? realRtt[task.RacerId % realRtt.Length] : -1;
                    row.Clear();
                    row.Append(label).Append(',').Append(kindName).Append(',').Append(weightLabel).Append(',').Append(seed).Append(',')
                        .Append(task.Id).Append(',').Append(task.Type).Append(',').Append(task.RacerId).Append(',').Append(F(task.CreatedMs)).Append(',')
                        .Append(task.PayloadBytes).Append(',').Append(F(task.DeadlineMs)).Append(',').Append(outcome.Node).Append(',')
                        .Append(outcome.NodeAvailable ? 1 : 0).Append(',').Append(F(outcome.LatencyMs)).Append(',').Append(F(outcome.BandwidthMbps)).Append(',')
                        .Append(F(outcome.Load)).Append(',').Append(F(outcome.UploadMs)).Append(',').Append(F(outcome.QueueWaitMs)).Append(',')
                        .Append(F(outcome.ProcessingMs)).Append(',').Append(F(outcome.ResponseMs)).Append(',').Append(outcome.DeadlineMet ? 1 : 0).Append(',')
                        .Append(decision.DeadlineRisk ? 1 : 0).Append(',').Append(F(outcome.BatteryMilliJoules)).Append(',')
                        .Append(S(decision.ScoreLocal)).Append(',').Append(S(decision.ScoreEdge1)).Append(',').Append(S(decision.ScoreEdge2)).Append(',')
                        .Append(S(decision.ScoreCloud)).Append(',').Append(real >= 0 ? real.ToString(Inv) : string.Empty);
                    csv.WriteLine(row.ToString());
                    count++;
                }
            }

            double seconds = lastMs / 1000.0;
            overall.RaceSeconds += seconds;
            perSeed.RaceSeconds += seconds;
            return count;
        }

        private static void Add(StrategySummary summary, EdgeOutcome outcome, EdgeDecision decision)
        {
            summary.Responses.Add(outcome.ResponseMs);
            summary.Misses += outcome.DeadlineMet ? 0 : 1;
            summary.Risks += decision.DeadlineRisk ? 1 : 0;
            summary.NodeCounts[(int)outcome.Node]++;
            summary.BatteryMilliJoules += outcome.BatteryMilliJoules;
        }

        internal static string F(double value) => value.ToString("0.000", Inv);

        private static string S(float score) => float.IsNaN(score) ? string.Empty : score.ToString("0.0000", Inv);
    }
}
