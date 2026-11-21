using System;
using System.Collections.Generic;
using System.IO;
using EdgePals.Edge.Experiments;
using EdgePals.Edge.Simulation;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// P14 SIMULATED edge experiments from the editor or batch mode:
    ///   Tools > EdgePals > Edge > Run Experiment (the default experiment), or
    ///   Unity.exe -batchmode -quit -projectPath ... -executeMethod EdgePals.EditorTools.EdgeExperimentRunner.Run -experiment default
    /// Results: persistentDataPath/Experiments/&lt;timestamp&gt;_&lt;name&gt;/ (tasks.csv, summary.csv, summary.txt,
    /// config.json), copied to _TempPlanning/ExperimentResults/. Also builds the default assets.
    /// </summary>
    public static class EdgeExperimentRunner
    {
        public const string Folder = "Assets/EdgePals/Data/Edge";
        public const string RecordingsFolder = Folder + "/Recordings";
        public const string DefaultExperimentPath = Folder + "/Experiment_default.asset";
        private const string ResourcesFolder = Folder + "/Resources/EdgePals";

        [MenuItem("Tools/EdgePals/Edge/Run Experiment", priority = 100)]
        public static void RunDefault()
        {
            RunNamed("default");
        }

        [MenuItem("Tools/EdgePals/Edge/Build Default Edge Assets", priority = 101)]
        public static void BuildDefaultsMenu()
        {
            BuildDefaults();
        }

        /// <summary>Batch-mode entry: -experiment &lt;name&gt; (default "default").</summary>
        public static void Run()
        {
            string name = "default";
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-experiment")
                {
                    name = args[i + 1];
                }
            }

            bool ok = RunNamed(name) != null;
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(ok ? 0 : 1);
            }
        }

        public static ExperimentResult RunNamed(string name)
        {
            BuildDefaults();
            ExperimentDefinition definition = Find(name);
            if (definition == null)
            {
                Debug.LogError("[SIMULATED EDGE] No experiment named '" + name + "' under " + Folder + ".");
                return null;
            }

            if (definition.recordings.Count == 0)
            {
                Debug.LogError("[SIMULATED EDGE] Experiment '" + name + "' has no recorded races. Record some first " +
                               "(PlayMode test EdgeRecordingCapture, or play with -edgeRecord and move the files into " + RecordingsFolder + ").");
                return null;
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string folder = Path.Combine(Application.persistentDataPath, "Experiments", stamp + "_" + definition.experimentName);
            ExperimentResult result = ExperimentRunner.Run(definition, folder);
            string copy = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "ExperimentResults", stamp + "_" + definition.experimentName));
            Directory.CreateDirectory(copy);
            foreach (string file in Directory.GetFiles(folder))
            {
                File.Copy(file, Path.Combine(copy, Path.GetFileName(file)), true);
            }

            Debug.Log("[SIMULATED EDGE] Experiment '" + definition.experimentName + "': " + result.TaskRows + " simulated tasks -> " + folder +
                      " (copy in " + copy + ")\n" + File.ReadAllText(Path.Combine(folder, "summary.txt")));
            return result;
        }

        public static ExperimentDefinition Find(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ExperimentDefinition", new[] { Folder }))
            {
                var definition = AssetDatabase.LoadAssetAtPath<ExperimentDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null && definition.experimentName == name)
                {
                    return definition;
                }
            }

            return null;
        }

        // -----------------------------------------------------------------
        // Default assets (every number an assumption, documented in DEVELOPMENT.md)
        // -----------------------------------------------------------------

        public static ExperimentDefinition BuildDefaults()
        {
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Folder);
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(RecordingsFolder);
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(ResourcesFolder);

            EdgeNodeProfile local = Node("EdgeNode_Local", n =>
            {
                n.kind = EdgeNodeKind.Local; n.distanceLabel = "On the phone"; n.baseLatencyMs = 0f; n.jitterMs = 0f;
                n.computeSpeed = 0.35f; n.capacity = 1; n.loadPenalty = 1f; n.loadPattern = LoadPattern.Constant; n.loadBase = 0.25f;
                n.failureProbabilityPerSecond = 0f; n.batteryMilliJoulesPerMs = 1.2f; n.localBandwidthMbps = 1000f;
            });
            EdgeNodeProfile edge1 = Node("EdgeNode_Edge1", n =>
            {
                n.kind = EdgeNodeKind.Edge1; n.distanceLabel = "Nearby (same city)"; n.baseLatencyMs = 8f; n.jitterMs = 3f;
                n.bandwidthMbps = 50f; n.bandwidthVariation = 0.2f; n.computeSpeed = 1f; n.capacity = 4; n.loadPenalty = 1f;
                n.loadPattern = LoadPattern.Sine; n.loadBase = 0.45f; n.loadAmplitude = 0.35f; n.loadPeriodSeconds = 30f;
                n.failureProbabilityPerSecond = 0.003f; n.recoverySeconds = 3f;
            });
            EdgeNodeProfile edge2 = Node("EdgeNode_Edge2", n =>
            {
                n.kind = EdgeNodeKind.Edge2; n.distanceLabel = "Regional"; n.baseLatencyMs = 14f; n.jitterMs = 5f;
                n.bandwidthMbps = 80f; n.bandwidthVariation = 0.15f; n.computeSpeed = 1.5f; n.capacity = 6; n.loadPenalty = 1f;
                n.loadPattern = LoadPattern.Bursty; n.loadBase = 0.3f; n.loadAmplitude = 0.6f; n.loadPeriodSeconds = 15f; n.burstSeconds = 4f;
                n.failureProbabilityPerSecond = 0.002f; n.recoverySeconds = 4f;
            });
            EdgeNodeProfile cloud = Node("EdgeNode_Cloud", n =>
            {
                n.kind = EdgeNodeKind.Cloud; n.distanceLabel = "Remote data centre"; n.baseLatencyMs = 45f; n.jitterMs = 15f;
                n.bandwidthMbps = 100f; n.bandwidthVariation = 0.1f; n.computeSpeed = 3f; n.capacity = 64; n.loadPenalty = 0.5f;
                n.loadPattern = LoadPattern.Constant; n.loadBase = 0.2f; n.failureProbabilityPerSecond = 0.0002f; n.recoverySeconds = 5f;
            });

            var environment = Asset<EdgeEnvironmentProfile>("EdgeEnvironment_Default");
            environment.nodes = new[] { local, edge1, edge2, cloud };
            environment.tickMs = 100f;
            environment.responseBytes = 64;
            EditorUtility.SetDirty(environment);

            var tasks = Asset<EdgeTaskSettings>("EdgeTaskSettings_Default");
            if (tasks.types == null || tasks.types.Length != 7)
            {
                tasks.types = EdgeTaskSettings.Defaults();
            }

            EditorUtility.SetDirty(tasks);
            var weights = Asset<AdaptiveWeights>("AdaptiveWeights_Default");
            EditorUtility.SetDirty(weights);

            var experiment = Asset<ExperimentDefinition>("Experiment_default");
            experiment.experimentName = "default";
            experiment.environment = environment;
            experiment.tasks = tasks;
            experiment.weights = weights;
            experiment.weightSweep = new List<WeightSet>
            {
                new WeightSet { alpha = 0.8f, beta = 0.1f, gamma = 0.1f },
                new WeightSet { alpha = 0.1f, beta = 0.8f, gamma = 0.1f },
                new WeightSet { alpha = 0.1f, beta = 0.1f, gamma = 0.8f }
            };
            experiment.recordings = new List<TextAsset>();
            foreach (string guid in AssetDatabase.FindAssets("t:TextAsset", new[] { RecordingsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase))
                {
                    experiment.recordings.Add(AssetDatabase.LoadAssetAtPath<TextAsset>(path));
                }
            }

            experiment.recordings.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            EditorUtility.SetDirty(experiment);

            string livePath = ResourcesFolder + "/EdgeLiveConfig.asset";
            var live = AssetDatabase.LoadAssetAtPath<EdgeLiveConfig>(livePath);
            if (live == null)
            {
                live = ScriptableObject.CreateInstance<EdgeLiveConfig>();
                AssetDatabase.CreateAsset(live, livePath);
            }

            live.environment = environment;
            live.tasks = tasks;
            live.weights = weights;
            EditorUtility.SetDirty(live);
            AssetDatabase.SaveAssets();
            return experiment;
        }

        private static EdgeNodeProfile Node(string name, Action<EdgeNodeProfile> setup)
        {
            var node = Asset<EdgeNodeProfile>(name);
            setup(node);
            EditorUtility.SetDirty(node);
            return node;
        }

        private static T Asset<T>(string name) where T : ScriptableObject
        {
            string path = Folder + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }
    }
}
