using UnityEngine;

namespace EdgePals.Edge.Simulation
{
    /// <summary>The four SIMULATED nodes of one experiment environment, in EdgeNodeKind order.</summary>
    [CreateAssetMenu(menuName = "EdgePals/Edge/Environment Profile", fileName = "EdgeEnvironment_New")]
    public sealed class EdgeEnvironmentProfile : ScriptableObject
    {
        public const int NodeCount = 4;

        [Tooltip("Local, Edge Server 1, Edge Server 2, Cloud - in that order.")]
        public EdgeNodeProfile[] nodes = new EdgeNodeProfile[NodeCount];

        [Tooltip("How often node state (load, latency, bandwidth, failures) is advanced, ms.")]
        [Min(10f)] public float tickMs = 100f;

        [Tooltip("Response payload returned to the phone, bytes (download time is added).")]
        [Min(0)] public int responseBytes = 64;

        public EdgeNodeProfile Node(EdgeNodeKind kind) => nodes != null && (int)kind < nodes.Length ? nodes[(int)kind] : null;
    }
}
