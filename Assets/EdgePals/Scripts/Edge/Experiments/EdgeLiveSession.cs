#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EdgePals.Core;
using EdgePals.Edge.Simulation;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Edge.Experiments
{
    /// <summary>
    /// Switches for the Edge layer during real play (development builds and the editor only).
    /// Off by default: the game runs exactly the same with them off.
    ///   -edgeLive     simulate the edge environment live while racing (overlay panel)
    ///   -edgeRecord   save every race's REAL event stream for replay experiments
    /// The debug overlay's F11 toggles the live session.
    /// </summary>
    public static class EdgeLab
    {
        public static bool LiveEnabled { get; set; }

        public static bool RecordRaces { get; set; }

        /// <summary>Where recordings go (default: persistentDataPath/Experiments/Recordings).</summary>
        public static string RecordFolder { get; set; }

        /// <summary>Raised with the saved file path after a race was recorded.</summary>
        public static event Action<string> Recorded;

        internal static void RaiseRecorded(string path) => Recorded?.Invoke(path);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            LiveEnabled |= Array.IndexOf(args, "-edgeLive") >= 0;
            RecordRaces |= Array.IndexOf(args, "-edgeRecord") >= 0;
            SceneManager.sceneLoaded += (scene, mode) => Attach(scene);
            Attach(SceneManager.GetActiveScene());
            DebugOverlay.ExtraText += EdgeLiveSession.AppendOverlay;
            DebugOverlay.ExtraKey += key =>
            {
                if (key == UnityEngine.InputSystem.Key.F11)
                {
                    LiveEnabled = !LiveEnabled;
                    GameLog.Info("[SIMULATED EDGE] live session " + (LiveEnabled ? "on (from the next race)" : "off") + ".");
                }
            };
        }

        private static void Attach(Scene scene)
        {
            if ((!LiveEnabled && !RecordRaces) || !ServiceLocator.TryGet(out RaceEvents events) || !ServiceLocator.TryGet(out RaceManager manager))
            {
                return;
            }

            var go = new GameObject("[SimulatedEdge]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<EdgeLiveSession>().Begin(events, manager, LiveEnabled, RecordRaces);
        }
    }

    /// <summary>
    /// The Edge layer watching a real race (development only): records the event stream and,
    /// if live mode is on, runs the SIMULATED environment and strategy on it as it happens,
    /// for the overlay. It only listens - the race never knows it is there.
    /// </summary>
    public sealed class EdgeLiveSession : MonoBehaviour
    {
        private const int MaxEvents = 65536;

        private static EdgeLiveSession _current;

        private readonly List<RaceEventData> _events = new List<RaceEventData>(MaxEvents);
        private readonly NodeObservation[] _observations = new NodeObservation[EdgeEnvironmentProfile.NodeCount];
        private readonly EdgeNodeKind[] _lastNode = new EdgeNodeKind[7];
        private RaceEvents _source;
        private RaceManager _manager;
        private TaskGenerator _generator;
        private EdgeEnvironment _environment;
        private ISelectionStrategy _strategy;
        private bool _live;
        private bool _record;
        private bool _saved;
        private int _tasks;
        private int _misses;

        public static EdgeLiveSession Current => _current;

        public void Begin(RaceEvents events, RaceManager manager, bool live, bool record)
        {
            _source = events;
            _manager = manager;
            _record = record;
            if (live)
            {
                var config = Resources.Load<EdgeLiveConfig>(EdgeLiveConfig.ResourcePath);
                if (config != null && config.environment != null && config.tasks != null)
                {
                    _live = true;
                    _generator = new TaskGenerator(config.tasks, 1024);
                    _environment = new EdgeEnvironment(config.environment, config.seed);
                    AdaptiveWeights w = config.weights;
                    _strategy = Strategies.Create(config.strategy, w != null ? w.alpha : 0.5f, w != null ? w.beta : 0.3f, w != null ? w.gamma : 0.2f);
                }
            }

            _source.Any += HandleEvent;
            _manager.RaceCompleted += HandleCompleted;
            _current = this;
        }

        private void OnDestroy()
        {
            if (_source != null)
            {
                _source.Any -= HandleEvent;
            }

            if (_manager != null)
            {
                _manager.RaceCompleted -= HandleCompleted;
            }

            if (_current == this)
            {
                _current = null;
            }
        }

        private void HandleEvent(RaceEventData e)
        {
            if (_record && _events.Count < MaxEvents)
            {
                _events.Add(e);
            }

            if (!_live)
            {
                return;
            }

            _generator.Feed(e);
            while (_generator.TryTake(out EdgeTask task))
            {
                double now = task.CreatedMs;
                _environment.AdvanceTo(now);
                for (int n = 0; n < _observations.Length; n++)
                {
                    _observations[n] = _environment.Observe((EdgeNodeKind)n, task, now);
                }

                EdgeDecision decision = _strategy.Choose(task, _observations);
                EdgeOutcome outcome = _environment.Execute(decision.Node, task, now);
                _lastNode[(int)task.Type] = decision.Node;
                _tasks++;
                _misses += outcome.DeadlineMet ? 0 : 1;
            }
        }

        private void HandleCompleted(RaceResults results)
        {
            if (!_record || _saved || _events.Count == 0)
            {
                return;
            }

            _saved = true;
            string folder = !string.IsNullOrEmpty(EdgeLab.RecordFolder)
                ? EdgeLab.RecordFolder
                : Path.Combine(Application.persistentDataPath, "Experiments", "Recordings");
            string label = results != null ? results.TrackId : "race";
            string path = Path.Combine(folder, label + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bytes");
            RaceEventRecording.Save(path, label, _events);
            GameLog.Info("[SIMULATED EDGE] race recorded for experiments: " + _events.Count + " REAL events -> " + path);
            EdgeLab.RaiseRecorded(path);
        }

        /// <summary>The overlay panel, clearly labelled as a simulation.</summary>
        public static void AppendOverlay(StringBuilder b)
        {
            EdgeLiveSession s = _current;
            if (s == null || !s._live)
            {
                return;
            }

            b.Append("\n-- SIMULATED EDGE (no real offloading) --\n");
            b.Append("Strategy ").Append(s._strategy.Kind.ToString()).Append("  tasks ").Append(s._tasks).Append("  miss ")
                .Append(s._tasks > 0 ? (100f * s._misses / s._tasks).ToString("0.0") : "0").Append("%\n");
            b.Append("Pos ").Append(s._lastNode[0].ToString()).Append("  Act ").Append(s._lastNode[1].ToString())
                .Append("  Col ").Append(s._lastNode[2].ToString()).Append("  Fin ").Append(s._lastNode[6].ToString()).Append('\n');
            double now = s._manager != null ? s._manager.ElapsedSeconds * 1000.0 : 0;
            var probe = new EdgeTask { PayloadBytes = 64, ComputeMs = 2f, DeadlineMs = 100f };
            b.Append("Load");
            for (int n = 0; n < EdgeEnvironmentProfile.NodeCount; n++)
            {
                NodeObservation o = s._environment.Observe((EdgeNodeKind)n, probe, now);
                b.Append(' ').Append(((EdgeNodeKind)n).ToString()).Append(' ').Append(o.Available ? (o.Load * 100f).ToString("0") + "%" : "DOWN");
            }
        }
    }
}
#endif
