using UnityEngine;

namespace EdgePals.Edge.Simulation
{
    /// <summary>The four node-selection strategies compared in the semester experiments.</summary>
    public enum StrategyKind
    {
        CloudOnly = 0,
        NearestEdge = 1,
        LoadBased = 2,
        Adaptive = 3
    }

    /// <summary>A strategy's choice for one task, with the per-node scores it looked at.</summary>
    public struct EdgeDecision
    {
        public EdgeNodeKind Node;

        /// <summary>Adaptive only: the score of each node (lower wins); NaN where not scored.</summary>
        public float ScoreLocal;
        public float ScoreEdge1;
        public float ScoreEdge2;
        public float ScoreCloud;

        /// <summary>Adaptive: no node was expected to meet the deadline; the lowest score was taken anyway.</summary>
        public bool DeadlineRisk;

        public float Score(EdgeNodeKind kind)
        {
            switch (kind)
            {
                case EdgeNodeKind.Local: return ScoreLocal;
                case EdgeNodeKind.Edge1: return ScoreEdge1;
                case EdgeNodeKind.Edge2: return ScoreEdge2;
                default: return ScoreCloud;
            }
        }
    }

    /// <summary>Chooses where a SIMULATED task is processed, from the nodes' current observations.</summary>
    public interface ISelectionStrategy
    {
        StrategyKind Kind { get; }

        /// <summary><paramref name="nodes"/> is indexed by EdgeNodeKind (Local, Edge1, Edge2, Cloud).</summary>
        EdgeDecision Choose(in EdgeTask task, NodeObservation[] nodes);
    }

    /// <summary>
    /// Min-max normalisation over the candidate nodes' current observations (P14): for each
    /// decision, value -> (value - min) / (max - min) over the nodes considered; when every
    /// candidate has the same value the result is 0 for all (no node is better on it).
    /// </summary>
    public static class EdgeNormalization
    {
        public static float MinMax(float value, float min, float max)
        {
            float range = max - min;
            return range > 1e-6f ? Mathf.Clamp01((value - min) / range) : 0f;
        }
    }

    /// <summary>1. Always the cloud.</summary>
    public sealed class CloudOnlyStrategy : ISelectionStrategy
    {
        public StrategyKind Kind => StrategyKind.CloudOnly;

        public EdgeDecision Choose(in EdgeTask task, NodeObservation[] nodes)
        {
            return Unscored(EdgeNodeKind.Cloud);
        }

        internal static EdgeDecision Unscored(EdgeNodeKind node)
        {
            return new EdgeDecision { Node = node, ScoreLocal = float.NaN, ScoreEdge1 = float.NaN, ScoreEdge2 = float.NaN, ScoreCloud = float.NaN };
        }
    }

    /// <summary>2. The edge server with the lowest base latency that is up; the cloud if neither is.</summary>
    public sealed class NearestEdgeStrategy : ISelectionStrategy
    {
        public StrategyKind Kind => StrategyKind.NearestEdge;

        public EdgeDecision Choose(in EdgeTask task, NodeObservation[] nodes)
        {
            NodeObservation e1 = nodes[(int)EdgeNodeKind.Edge1];
            NodeObservation e2 = nodes[(int)EdgeNodeKind.Edge2];
            EdgeNodeKind near = e1.BaseLatencyMs <= e2.BaseLatencyMs ? EdgeNodeKind.Edge1 : EdgeNodeKind.Edge2;
            EdgeNodeKind far = near == EdgeNodeKind.Edge1 ? EdgeNodeKind.Edge2 : EdgeNodeKind.Edge1;
            EdgeNodeKind pick = nodes[(int)near].Available ? near : nodes[(int)far].Available ? far : EdgeNodeKind.Cloud;
            return CloudOnlyStrategy.Unscored(pick);
        }
    }

    /// <summary>3. The least-loaded edge server that is up; the cloud if neither is.</summary>
    public sealed class LoadBasedStrategy : ISelectionStrategy
    {
        public StrategyKind Kind => StrategyKind.LoadBased;

        public EdgeDecision Choose(in EdgeTask task, NodeObservation[] nodes)
        {
            NodeObservation e1 = nodes[(int)EdgeNodeKind.Edge1];
            NodeObservation e2 = nodes[(int)EdgeNodeKind.Edge2];
            EdgeNodeKind pick;
            if (e1.Available && e2.Available)
            {
                pick = e1.Load <= e2.Load ? EdgeNodeKind.Edge1 : EdgeNodeKind.Edge2;
            }
            else
            {
                pick = e1.Available ? EdgeNodeKind.Edge1 : e2.Available ? EdgeNodeKind.Edge2 : EdgeNodeKind.Cloud;
            }

            return CloudOnlyStrategy.Unscored(pick);
        }
    }

    /// <summary>
    /// 4. Adaptive: Score(j) = alpha x NormLatency(j) + beta x NormLoad(j) + gamma x
    /// (1 - NormBandwidth(j)) over every available node (Local, Edge1, Edge2, Cloud), each
    /// value min-max normalised over those nodes. Lowest score among the valid nodes wins -
    /// valid = available and estimated response within the deadline. If no node is valid,
    /// the lowest-scoring available node is taken and the decision is marked as a deadline risk.
    /// </summary>
    public sealed class AdaptiveStrategy : ISelectionStrategy
    {
        private readonly float _alpha;
        private readonly float _beta;
        private readonly float _gamma;
        private readonly float[] _scores = new float[EdgeEnvironmentProfile.NodeCount];

        public AdaptiveStrategy(float alpha, float beta, float gamma)
        {
            _alpha = alpha;
            _beta = beta;
            _gamma = gamma;
        }

        public StrategyKind Kind => StrategyKind.Adaptive;

        public float Alpha => _alpha;
        public float Beta => _beta;
        public float Gamma => _gamma;

        public EdgeDecision Choose(in EdgeTask task, NodeObservation[] nodes)
        {
            float minLat = float.MaxValue, maxLat = float.MinValue;
            float minLoad = float.MaxValue, maxLoad = float.MinValue;
            float minBw = float.MaxValue, maxBw = float.MinValue;
            int candidates = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (!nodes[i].Available)
                {
                    continue;
                }

                candidates++;
                minLat = Mathf.Min(minLat, nodes[i].LatencyMs);
                maxLat = Mathf.Max(maxLat, nodes[i].LatencyMs);
                minLoad = Mathf.Min(minLoad, nodes[i].Load);
                maxLoad = Mathf.Max(maxLoad, nodes[i].Load);
                minBw = Mathf.Min(minBw, nodes[i].BandwidthMbps);
                maxBw = Mathf.Max(maxBw, nodes[i].BandwidthMbps);
            }

            int best = -1;
            int bestAny = -1;
            for (int i = 0; i < nodes.Length; i++)
            {
                _scores[i] = float.NaN;
                if (!nodes[i].Available)
                {
                    continue;
                }

                float score = _alpha * EdgeNormalization.MinMax(nodes[i].LatencyMs, minLat, maxLat)
                              + _beta * EdgeNormalization.MinMax(nodes[i].Load, minLoad, maxLoad)
                              + _gamma * (1f - EdgeNormalization.MinMax(nodes[i].BandwidthMbps, minBw, maxBw));
                _scores[i] = score;
                if (bestAny < 0 || score < _scores[bestAny])
                {
                    bestAny = i;
                }

                bool valid = nodes[i].EstimatedResponseMs <= task.DeadlineMs;
                if (valid && (best < 0 || score < _scores[best]))
                {
                    best = i;
                }
            }

            var decision = new EdgeDecision
            {
                ScoreLocal = _scores[0], ScoreEdge1 = _scores[1], ScoreEdge2 = _scores[2], ScoreCloud = _scores[3]
            };
            if (candidates == 0)
            {
                decision.Node = EdgeNodeKind.Cloud;
                decision.DeadlineRisk = true;
            }
            else if (best >= 0)
            {
                decision.Node = (EdgeNodeKind)best;
            }
            else
            {
                decision.Node = (EdgeNodeKind)bestAny;
                decision.DeadlineRisk = true;
            }

            return decision;
        }
    }

    /// <summary>Makes a strategy by kind.</summary>
    public static class Strategies
    {
        public static ISelectionStrategy Create(StrategyKind kind, float alpha, float beta, float gamma)
        {
            switch (kind)
            {
                case StrategyKind.CloudOnly: return new CloudOnlyStrategy();
                case StrategyKind.NearestEdge: return new NearestEdgeStrategy();
                case StrategyKind.LoadBased: return new LoadBasedStrategy();
                default: return new AdaptiveStrategy(alpha, beta, gamma);
            }
        }
    }
}
