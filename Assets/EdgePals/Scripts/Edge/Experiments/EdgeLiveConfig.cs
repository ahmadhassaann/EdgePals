using EdgePals.Edge.Simulation;
using UnityEngine;

namespace EdgePals.Edge.Experiments
{
    /// <summary>
    /// Settings for the live SIMULATED edge session during real play (development only).
    /// Loaded from Resources/EdgePals/EdgeLiveConfig.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Edge/Live Config", fileName = "EdgeLiveConfig")]
    public sealed class EdgeLiveConfig : ScriptableObject
    {
        public const string ResourcePath = "EdgePals/EdgeLiveConfig";

        [Tooltip("The simulated nodes.")]
        public EdgeEnvironmentProfile environment;

        [Tooltip("Task costs and rates.")]
        public EdgeTaskSettings tasks;

        [Tooltip("Adaptive weights.")]
        public AdaptiveWeights weights;

        [Tooltip("Strategy used while playing.")]
        public StrategyKind strategy = StrategyKind.Adaptive;

        [Tooltip("Environment seed for live sessions.")]
        public int seed = 1;
    }
}
