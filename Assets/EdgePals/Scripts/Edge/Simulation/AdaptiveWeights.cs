using UnityEngine;

namespace EdgePals.Edge.Simulation
{
    /// <summary>alpha / beta / gamma of the Adaptive strategy's score (P14).</summary>
    [CreateAssetMenu(menuName = "EdgePals/Edge/Adaptive Weights", fileName = "AdaptiveWeights")]
    public sealed class AdaptiveWeights : ScriptableObject
    {
        [Tooltip("Weight of the normalised latency.")]
        [Range(0f, 1f)] public float alpha = 0.5f;

        [Tooltip("Weight of the normalised load.")]
        [Range(0f, 1f)] public float beta = 0.3f;

        [Tooltip("Weight of (1 - normalised bandwidth).")]
        [Range(0f, 1f)] public float gamma = 0.2f;
    }
}
