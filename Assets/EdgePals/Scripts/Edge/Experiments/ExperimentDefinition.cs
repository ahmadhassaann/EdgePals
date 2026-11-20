using System;
using System.Collections.Generic;
using EdgePals.Edge.Simulation;
using UnityEngine;

namespace EdgePals.Edge.Experiments
{
    /// <summary>One alpha/beta/gamma setting in a weight sweep.</summary>
    [Serializable]
    public struct WeightSet
    {
        public float alpha;
        public float beta;
        public float gamma;

        public string Label => "a" + alpha.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                               "_b" + beta.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                               "_g" + gamma.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A reproducible experiment (P14 EXPERIMENT DATA): which recorded races, which seeds, which
    /// strategies, which simulated environment and task costs, and (optionally) an Adaptive
    /// weight sweep. Same definition + same recordings = byte-identical CSVs.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Edge/Experiment", fileName = "Experiment_New")]
    public sealed class ExperimentDefinition : ScriptableObject
    {
        [Tooltip("Name used for the output folder.")]
        public string experimentName = "default";

        [Tooltip("Environment seeds; every strategy runs once per seed per recording.")]
        public int[] seeds = { 1, 2, 3, 4, 5 };

        [Tooltip("Strategies to compare.")]
        public StrategyKind[] strategies = { StrategyKind.CloudOnly, StrategyKind.NearestEdge, StrategyKind.LoadBased, StrategyKind.Adaptive };

        [Tooltip("The simulated nodes.")]
        public EdgeEnvironmentProfile environment;

        [Tooltip("Task payloads, compute costs, deadlines and rates.")]
        public EdgeTaskSettings tasks;

        [Tooltip("Adaptive weights for the main runs.")]
        public AdaptiveWeights weights;

        [Tooltip("Optional: extra Adaptive runs with these weights (alpha/beta/gamma sweep).")]
        public List<WeightSet> weightSweep = new List<WeightSet>();

        [Tooltip("Run the weight sweep on the first seed only (keeps the CSV small).")]
        public bool sweepFirstSeedOnly = true;

        [Tooltip("Recorded race event streams (.bytes) to replay - the identical workload for every strategy.")]
        public List<TextAsset> recordings = new List<TextAsset>();
    }
}
