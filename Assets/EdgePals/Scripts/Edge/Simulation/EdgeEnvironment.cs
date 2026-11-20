using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Edge.Simulation
{
    /// <summary>
    /// The SIMULATED edge environment (P14): four nodes whose latency, bandwidth, background
    /// load and availability change every tick from a seeded random generator, so the same
    /// seed and the same task stream always give the same numbers. Nothing is sent over any
    /// network - this is a model.
    ///
    /// Response time of a task on a node (ms):
    ///   one-way latency + upload (payload x 8 / bandwidth) + queue wait (until a processing
    ///   slot is free) + processing (compute / speed x (1 + penalty x background load)) +
    ///   download (response bytes) + one-way latency.
    /// Local has no network part but a slow CPU and a battery estimate. A task sent to a node
    /// that is down times out: it counts as a miss with a response of twice its deadline.
    /// No allocation after construction.
    /// </summary>
    public sealed class EdgeEnvironment
    {
        private sealed class NodeState
        {
            public EdgeNodeProfile Profile;
            public SeededRandom Random;
            public float OneWayMs;
            public float BandwidthMbps;
            public float BackgroundLoad;
            public bool Available = true;
            public double DownUntilMs;
            public double NextBurstMs;
            public double BurstEndMs;
            public double[] SlotFreeMs;
        }

        private readonly EdgeEnvironmentProfile _profile;
        private readonly NodeState[] _nodes = new NodeState[EdgeEnvironmentProfile.NodeCount];
        private double _nextTickMs;

        public int Seed { get; }

        public EdgeEnvironment(EdgeEnvironmentProfile profile, int seed)
        {
            _profile = profile;
            Seed = seed;
            for (int i = 0; i < _nodes.Length; i++)
            {
                EdgeNodeProfile node = profile.nodes[i];
                _nodes[i] = new NodeState
                {
                    Profile = node,
                    Random = new SeededRandom(SeedUtility.Combine(seed, 7919, i)),
                    SlotFreeMs = new double[Mathf.Max(1, node != null ? node.capacity : 1)]
                };
            }

            _nextTickMs = 0;
            Tick(0);
        }

        public EdgeEnvironmentProfile Profile => _profile;

        public EdgeNodeProfile NodeProfile(EdgeNodeKind kind) => _nodes[(int)kind].Profile;

        /// <summary>Brings every node's state up to <paramref name="nowMs"/> (fixed ticks).</summary>
        public void AdvanceTo(double nowMs)
        {
            while (_nextTickMs <= nowMs)
            {
                Tick(_nextTickMs);
            }
        }

        private void Tick(double t)
        {
            float tickSeconds = _profile.tickMs / 1000f;
            for (int i = 0; i < _nodes.Length; i++)
            {
                NodeState n = _nodes[i];
                EdgeNodeProfile p = n.Profile;
                if (p == null)
                {
                    n.Available = false;
                    continue;
                }

                // Triangular jitter in [-jitter, +jitter].
                float jitter = (n.Random.NextFloat() - n.Random.NextFloat()) * p.jitterMs;
                n.OneWayMs = p.IsLocal ? 0f : Mathf.Max(0.1f, p.baseLatencyMs + jitter);
                float variation = (n.Random.NextFloat() * 2f - 1f) * p.bandwidthVariation;
                n.BandwidthMbps = p.IsLocal ? p.localBandwidthMbps : Mathf.Max(0.1f, p.bandwidthMbps * (1f + variation));
                n.BackgroundLoad = Mathf.Clamp01(LoadAt(n, p, t));

                if (!n.Available && t >= n.DownUntilMs)
                {
                    n.Available = true;
                }
                else if (n.Available && n.Random.NextFloat() < p.failureProbabilityPerSecond * tickSeconds)
                {
                    n.Available = false;
                    n.DownUntilMs = t + p.recoverySeconds * 1000.0;
                }
            }

            _nextTickMs = t + _profile.tickMs;
        }

        private static float LoadAt(NodeState n, EdgeNodeProfile p, double t)
        {
            double seconds = t / 1000.0;
            switch (p.loadPattern)
            {
                case LoadPattern.Sine:
                    return p.loadBase + p.loadAmplitude * (float)System.Math.Sin(seconds * 2.0 * System.Math.PI / p.loadPeriodSeconds);
                case LoadPattern.Step:
                    return p.loadBase + ((int)(seconds / (p.loadPeriodSeconds * 0.5)) % 2 == 0 ? -p.loadAmplitude : p.loadAmplitude);
                case LoadPattern.Bursty:
                    if (t >= n.NextBurstMs && t >= n.BurstEndMs)
                    {
                        // Next burst at a seeded random gap around the period.
                        n.BurstEndMs = n.NextBurstMs + p.burstSeconds * 1000.0;
                        n.NextBurstMs = n.BurstEndMs + (0.5 + n.Random.NextFloat()) * p.loadPeriodSeconds * 1000.0;
                    }

                    return p.loadBase + (t < n.BurstEndMs && t >= n.BurstEndMs - p.burstSeconds * 1000.0 ? p.loadAmplitude : 0f);
                default:
                    return p.loadBase;
            }
        }

        // -----------------------------------------------------------------
        // Observing and running tasks
        // -----------------------------------------------------------------

        /// <summary>What a strategy can see about a node for this task right now.</summary>
        public NodeObservation Observe(EdgeNodeKind kind, in EdgeTask task, double nowMs)
        {
            NodeState n = _nodes[(int)kind];
            var o = new NodeObservation { Available = n.Available && n.Profile != null };
            if (n.Profile == null)
            {
                return o;
            }

            o.LatencyMs = n.OneWayMs * 2f;
            o.BaseLatencyMs = n.Profile.IsLocal ? 0f : n.Profile.baseLatencyMs * 2f;
            o.BandwidthMbps = n.BandwidthMbps;
            o.Load = n.BackgroundLoad + Occupancy(n, nowMs);
            Compute(n, task, nowMs, out _, out float wait, out float processing, out float response);
            o.EstimatedResponseMs = response;
            return o;
        }

        /// <summary>Runs the task on the node: takes a processing slot and returns the simulated outcome.</summary>
        public EdgeOutcome Execute(EdgeNodeKind kind, in EdgeTask task, double nowMs)
        {
            NodeState n = _nodes[(int)kind];
            var outcome = new EdgeOutcome
            {
                Node = kind,
                NodeAvailable = n.Available && n.Profile != null,
                LatencyMs = n.OneWayMs * 2f,
                BandwidthMbps = n.BandwidthMbps,
                Load = n.BackgroundLoad + Occupancy(n, nowMs)
            };

            if (!outcome.NodeAvailable)
            {
                outcome.ResponseMs = task.DeadlineMs * 2f;
                outcome.DeadlineMet = false;
                return outcome;
            }

            int slot = Compute(n, task, nowMs, out float upload, out float wait, out float processing, out float response);
            double arrival = nowMs + n.OneWayMs + upload;
            n.SlotFreeMs[slot] = arrival + wait + processing;
            outcome.UploadMs = upload;
            outcome.QueueWaitMs = wait;
            outcome.ProcessingMs = processing;
            outcome.ResponseMs = response;
            outcome.DeadlineMet = response <= task.DeadlineMs;
            outcome.BatteryMilliJoules = n.Profile.IsLocal ? processing * n.Profile.batteryMilliJoulesPerMs : 0f;
            return outcome;
        }

        private int Compute(NodeState n, in EdgeTask task, double nowMs, out float upload, out float wait, out float processing, out float response)
        {
            EdgeNodeProfile p = n.Profile;
            upload = p.IsLocal ? 0f : task.PayloadBytes * 8f / (n.BandwidthMbps * 1000f);
            float download = p.IsLocal ? 0f : _profile.responseBytes * 8f / (n.BandwidthMbps * 1000f);
            double arrival = nowMs + n.OneWayMs + upload;
            int slot = 0;
            for (int i = 1; i < n.SlotFreeMs.Length; i++)
            {
                if (n.SlotFreeMs[i] < n.SlotFreeMs[slot])
                {
                    slot = i;
                }
            }

            wait = (float)System.Math.Max(0.0, n.SlotFreeMs[slot] - arrival);
            processing = task.ComputeMs / p.computeSpeed * (1f + p.loadPenalty * n.BackgroundLoad);
            response = n.OneWayMs + upload + wait + processing + download + n.OneWayMs;
            return slot;
        }

        /// <summary>
        /// Queued work on the node: the backlog still to process in its slots, per slot, in units
        /// of <see cref="BacklogUnitMs"/> (so a slot with 100 ms of work waiting adds 1.0). Unlike
        /// "busy slots / capacity" this keeps growing while work piles up on a small node.
        /// </summary>
        private static float Occupancy(NodeState n, double nowMs)
        {
            double backlog = 0;
            for (int i = 0; i < n.SlotFreeMs.Length; i++)
            {
                backlog += System.Math.Max(0.0, n.SlotFreeMs[i] - nowMs);
            }

            return (float)(backlog / (n.SlotFreeMs.Length * BacklogUnitMs));
        }

        public const double BacklogUnitMs = 100.0;
    }
}
