using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EdgePals.Edge.Simulation;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.Edge.Experiments
{
    /// <summary>summary.csv, summary.txt and config.json for an experiment run (P14).</summary>
    public static class ExperimentWriter
    {
        public static void WriteSummary(string path, ExperimentResult result)
        {
            var b = new StringBuilder();
            b.Append("scope,strategy,weights,seed,tasks,sim_mean_response_ms,sim_median_response_ms,sim_p95_response_ms,sim_deadline_miss_pct," +
                     "sim_deadline_risk_decisions,share_local,share_edge1,share_edge2,share_cloud,sim_throughput_tasks_per_s,sim_battery_mj_total\n");
            foreach (StrategySummary s in result.Overall)
            {
                Row(b, s);
            }

            foreach (StrategySummary s in result.PerSeed)
            {
                Row(b, s);
            }

            File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
        }

        private static void Row(StringBuilder b, StrategySummary s)
        {
            b.Append(s.Scope).Append(',').Append(s.Strategy).Append(',').Append(s.Weights).Append(',').Append(s.Seed < 0 ? "all" : s.Seed.ToString())
                .Append(',').Append(s.Tasks).Append(',').Append(ExperimentRunner.F(s.Mean)).Append(',').Append(ExperimentRunner.F(s.Percentile(0.5)))
                .Append(',').Append(ExperimentRunner.F(s.Percentile(0.95))).Append(',').Append(ExperimentRunner.F(s.MissPercent)).Append(',')
                .Append(s.Risks).Append(',').Append(ExperimentRunner.F(s.Share(EdgeNodeKind.Local))).Append(',')
                .Append(ExperimentRunner.F(s.Share(EdgeNodeKind.Edge1))).Append(',').Append(ExperimentRunner.F(s.Share(EdgeNodeKind.Edge2))).Append(',')
                .Append(ExperimentRunner.F(s.Share(EdgeNodeKind.Cloud))).Append(',').Append(ExperimentRunner.F(s.Throughput)).Append(',')
                .Append(ExperimentRunner.F(s.BatteryMilliJoules)).Append('\n');
        }

        /// <summary>A short plain-language reading of the results (every number is SIMULATED).</summary>
        public static void WriteExplanation(string path, ExperimentResult result, ExperimentDefinition definition)
        {
            var b = new StringBuilder();
            b.Append("EdgePals P14 - SIMULATED edge experiment '").Append(definition.experimentName).Append("'\n");
            b.Append("All processing below is SIMULATED. Tasks come from REAL recorded race events; no task was sent to any server.\n\n");
            StrategySummary cloud = null;
            StrategySummary adaptive = null;
            foreach (StrategySummary s in result.Overall)
            {
                b.Append(s.Strategy).Append(s.Weights != "-" ? " (" + s.Weights + ")" : string.Empty).Append(": mean ")
                    .Append(ExperimentRunner.F(s.Mean)).Append(" ms, median ").Append(ExperimentRunner.F(s.Percentile(0.5))).Append(" ms, p95 ")
                    .Append(ExperimentRunner.F(s.Percentile(0.95))).Append(" ms, deadline misses ").Append(ExperimentRunner.F(s.MissPercent))
                    .Append("%, nodes L/E1/E2/C = ").Append(Pct(s.Share(EdgeNodeKind.Local))).Append('/').Append(Pct(s.Share(EdgeNodeKind.Edge1)))
                    .Append('/').Append(Pct(s.Share(EdgeNodeKind.Edge2))).Append('/').Append(Pct(s.Share(EdgeNodeKind.Cloud))).Append(" %\n");
                if (s.Strategy == StrategyKind.CloudOnly && cloud == null)
                {
                    cloud = s;
                }

                if (s.Strategy == StrategyKind.Adaptive && adaptive == null)
                {
                    adaptive = s;
                }
            }

            if (cloud != null && adaptive != null)
            {
                b.Append('\n');
                bool better = adaptive.Mean < cloud.Mean;
                b.Append(better ? "Adaptive beats Cloud-Only on mean response (" : "Adaptive does NOT beat Cloud-Only on mean response (")
                    .Append(ExperimentRunner.F(adaptive.Mean)).Append(" vs ").Append(ExperimentRunner.F(cloud.Mean)).Append(" ms).\n");
                b.Append(better
                    ? "Why: every Cloud-Only task pays the cloud's long round trip, while Adaptive sends each task to the node with the best " +
                      "mix of latency, load and bandwidth that is still expected to meet the deadline - small, frequent tasks stay on the " +
                      "phone or a nearby edge server, and work moves to the cloud only when the edges are busy or down.\n"
                    : "Why: in this environment the cloud's round trip is short or the edges are too busy, so the score's preference for low " +
                      "latency and load does not pay off. This is reported as measured; change the profile or weights to explore.\n");

                StrategySummary fastest = adaptive;
                foreach (StrategySummary s in result.Overall)
                {
                    if (s.Mean < fastest.Mean)
                    {
                        fastest = s;
                    }
                }

                if (fastest != adaptive)
                {
                    b.Append("\nAdaptive (").Append(adaptive.Weights).Append(") is NOT the fastest on mean response: ").Append(fastest.Strategy)
                        .Append(fastest.Weights != "-" ? " (" + fastest.Weights + ")" : string.Empty).Append(" is (")
                        .Append(ExperimentRunner.F(fastest.Mean)).Append(" ms). Why: the score uses network latency, load and bandwidth but no ")
                        .Append("processing-time term. The phone has no network latency and the highest internal bandwidth, so it wins many ")
                        .Append("decisions (").Append(Pct(adaptive.Share(EdgeNodeKind.Local))).Append("% of tasks) although its slow CPU and ")
                        .Append("single queue make the full response longer; the deadline check keeps those tasks within their deadlines ")
                        .Append("(misses ").Append(ExperimentRunner.F(adaptive.MissPercent)).Append("%) but not fast (p95 ")
                        .Append(ExperimentRunner.F(adaptive.Percentile(0.95))).Append(" ms). Adding a processing/response-time term to the score, ")
                        .Append("or using the estimated response as the latency input, would address this.\n");
                }
            }

            File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
        }

        private static string Pct(double share) => (share * 100.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        // -----------------------------------------------------------------
        // config.json - every parameter, for reproducing the run
        // -----------------------------------------------------------------

        [Serializable]
        private sealed class Config
        {
            public string note = "SIMULATED edge environment; tasks generated from REAL recorded race events. " +
                                 "Normalisation: min-max over the available candidate nodes per decision (equal values -> 0).";
            public string experimentName;
            public int[] seeds;
            public string[] strategies;
            public float alpha;
            public float beta;
            public float gamma;
            public List<WeightSet> weightSweep;
            public List<RecordingInfo> recordings = new List<RecordingInfo>();
            public float tickMs;
            public int responseBytes;
            public float positionUpdateHz;
            public List<TaskInfo> tasks = new List<TaskInfo>();
            public List<NodeInfo> nodes = new List<NodeInfo>();
        }

        [Serializable]
        private sealed class RecordingInfo
        {
            public string label;
            public int events;
        }

        [Serializable]
        private sealed class TaskInfo
        {
            public string type;
            public int payloadBytes;
            public float computeMs;
            public float deadlineMs;
            public float minIntervalMs;
        }

        [Serializable]
        private sealed class NodeInfo
        {
            public string kind;
            public string distance;
            public float oneWayLatencyMs;
            public float jitterMs;
            public float bandwidthMbps;
            public float bandwidthVariation;
            public float computeSpeed;
            public int capacity;
            public float loadPenalty;
            public string loadPattern;
            public float loadBase;
            public float loadAmplitude;
            public float loadPeriodSeconds;
            public float burstSeconds;
            public float failureProbabilityPerSecond;
            public float recoverySeconds;
            public float batteryMilliJoulesPerMs;
        }

        public static void WriteConfig(string path, ExperimentDefinition d, List<KeyValuePair<string, List<RaceEventData>>> recordings)
        {
            var config = new Config
            {
                experimentName = d.experimentName,
                seeds = d.seeds,
                strategies = Array.ConvertAll(d.strategies, s => s.ToString()),
                alpha = d.weights != null ? d.weights.alpha : 0.5f,
                beta = d.weights != null ? d.weights.beta : 0.3f,
                gamma = d.weights != null ? d.weights.gamma : 0.2f,
                weightSweep = d.weightSweep,
                tickMs = d.environment.tickMs,
                responseBytes = d.environment.responseBytes,
                positionUpdateHz = d.tasks.positionUpdateHz
            };

            foreach (KeyValuePair<string, List<RaceEventData>> r in recordings)
            {
                config.recordings.Add(new RecordingInfo { label = r.Key, events = r.Value.Count });
            }

            for (int i = 0; i < 7; i++)
            {
                EdgeTaskTypeSettings t = d.tasks.For((EdgeTaskType)i);
                config.tasks.Add(new TaskInfo
                {
                    type = ((EdgeTaskType)i).ToString(), payloadBytes = t.payloadBytes, computeMs = t.computeMs, deadlineMs = t.deadlineMs,
                    minIntervalMs = t.minIntervalMs
                });
            }

            foreach (EdgeNodeProfile n in d.environment.nodes)
            {
                if (n == null)
                {
                    continue;
                }

                config.nodes.Add(new NodeInfo
                {
                    kind = n.kind.ToString(), distance = n.distanceLabel, oneWayLatencyMs = n.baseLatencyMs, jitterMs = n.jitterMs,
                    bandwidthMbps = n.bandwidthMbps, bandwidthVariation = n.bandwidthVariation, computeSpeed = n.computeSpeed,
                    capacity = n.capacity, loadPenalty = n.loadPenalty, loadPattern = n.loadPattern.ToString(), loadBase = n.loadBase,
                    loadAmplitude = n.loadAmplitude, loadPeriodSeconds = n.loadPeriodSeconds, burstSeconds = n.burstSeconds,
                    failureProbabilityPerSecond = n.failureProbabilityPerSecond, recoverySeconds = n.recoverySeconds,
                    batteryMilliJoulesPerMs = n.batteryMilliJoulesPerMs
                });
            }

            File.WriteAllText(path, JsonUtility.ToJson(config, true), new UTF8Encoding(false));
        }
    }
}
