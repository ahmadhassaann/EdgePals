using UnityEngine;

namespace EdgePals.Edge.Simulation
{
    /// <summary>How a node's background load changes over time (seeded, reproducible).</summary>
    public enum LoadPattern
    {
        Constant = 0,
        Sine = 1,
        Step = 2,
        Bursty = 3
    }

    /// <summary>
    /// One SIMULATED processing node (P14): Local (the phone), Edge Server 1, Edge Server 2 or
    /// the Cloud. Every number is an assumption for the experiment, documented in
    /// DEVELOPMENT.md - nothing here is measured from a real server.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Edge/Node Profile", fileName = "EdgeNode_New")]
    public sealed class EdgeNodeProfile : ScriptableObject
    {
        [Tooltip("Which node this is.")]
        public EdgeNodeKind kind = EdgeNodeKind.Edge1;

        [Tooltip("Shown in reports, e.g. 'Nearby (same city)'.")]
        public string distanceLabel = "Nearby";

        [Header("Network (Local ignores these)")]
        [Tooltip("One-way network latency, ms. A task pays it twice (there and back).")]
        [Min(0f)] public float baseLatencyMs = 10f;

        [Tooltip("Jitter: each tick the one-way latency varies by up to +/- this many ms (triangular distribution).")]
        [Min(0f)] public float jitterMs = 3f;

        [Tooltip("Uplink bandwidth, Mbps.")]
        [Min(0.1f)] public float bandwidthMbps = 50f;

        [Tooltip("Bandwidth varies by up to +/- this fraction each tick.")]
        [Range(0f, 0.9f)] public float bandwidthVariation = 0.2f;

        [Header("Compute")]
        [Tooltip("Speed relative to the reference machine (task compute ms / speed).")]
        [Min(0.01f)] public float computeSpeed = 1f;

        [Tooltip("Tasks processed at the same time.")]
        [Min(1)] public int capacity = 4;

        [Tooltip("Processing slows by (1 + this x load) under background load.")]
        [Min(0f)] public float loadPenalty = 1f;

        [Header("Background load")]
        public LoadPattern loadPattern = LoadPattern.Constant;

        [Tooltip("Background load level, 0..1.")]
        [Range(0f, 1f)] public float loadBase = 0.3f;

        [Tooltip("Sine/step: swing above and below the base. Bursty: extra load during a burst.")]
        [Range(0f, 1f)] public float loadAmplitude = 0.2f;

        [Tooltip("Sine/step period, or the average gap between bursts, seconds.")]
        [Min(0.5f)] public float loadPeriodSeconds = 20f;

        [Tooltip("Bursty: how long a burst lasts, seconds.")]
        [Min(0.1f)] public float burstSeconds = 3f;

        [Header("Availability")]
        [Tooltip("Chance per second that the node goes down.")]
        [Range(0f, 0.2f)] public float failureProbabilityPerSecond = 0.001f;

        [Tooltip("How long it stays down, seconds.")]
        [Min(0f)] public float recoverySeconds = 3f;

        [Header("Local only")]
        [Tooltip("Battery estimate: millijoules per millisecond of on-device processing (rough).")]
        [Min(0f)] public float batteryMilliJoulesPerMs = 0f;

        [Tooltip("Local: the device's internal 'bandwidth' for the adaptive score (no network).")]
        [Min(1f)] public float localBandwidthMbps = 1000f;

        public bool IsLocal => kind == EdgeNodeKind.Local;
    }
}
