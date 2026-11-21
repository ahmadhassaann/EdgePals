using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// P11 test tooling: a Windows development build used as the second player in the online
    /// tests (the editor is the host). Written to Builds/TestClient (git-ignored). The test
    /// starts it with "-epAutoTest" so it joins and races by itself; release builds never
    /// contain that code. The active build target is put back to Android afterwards.
    /// </summary>
    public static class EdgePalsTestBuilds
    {
        public const string ClientPath = "Builds/TestClient/EdgePals.exe";

        [MenuItem("Tools/EdgePals/Tests/Build Windows Test Client", priority = 200)]
        public static void BuildWindowsTestClient()
        {
            BuildTarget previous = EditorUserBuildSettings.activeBuildTarget;
            BuildTargetGroup previousGroup = BuildPipeline.GetBuildTargetGroup(previous);
            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    scenes.Add(scene.path);
                }
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = ClientPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[EdgePals] Windows test client: " + report.summary.result + " (" + report.summary.totalErrors + " errors) -> " + ClientPath);

            if (previous != BuildTarget.StandaloneWindows64)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previous);
            }

            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
