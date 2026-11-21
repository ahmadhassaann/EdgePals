using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P16 builds. Menu: Tools > EdgePals > Build. Batch:
    /// <code>
    /// Unity.exe -batchmode -quit -projectPath &lt;path&gt; -executeMethod EdgePals.EditorTools.Build.EdgePalsAndroidBuild.BuildDevApk
    /// Unity.exe -batchmode -quit -projectPath &lt;path&gt; -executeMethod EdgePals.EditorTools.Build.EdgePalsAndroidBuild.BuildReleaseAab
    /// Unity.exe -batchmode -quit -projectPath &lt;path&gt; -executeMethod EdgePals.EditorTools.Build.EdgePalsAndroidBuild.BuildWindowsPerf
    /// </code>
    ///
    /// - Dev APK: development build with the profiler auto-connecting and script debugging, for
    ///   testing on the Vivo Y20 (installs with adb, signed with the debug key).
    /// - Release AAB: the store build, signed with the upload key whose location and passwords
    ///   come from environment variables (EDGEPALS_KEYSTORE, EDGEPALS_KEYSTORE_PASS,
    ///   EDGEPALS_KEY_ALIAS, EDGEPALS_KEY_PASS) - never from the project, so no secret is ever
    ///   committed.
    /// - Windows perf build: the same content as a Windows development build, for profiling on
    ///   the PC when no phone is connected.
    /// Each build writes a size report to Builds/Reports/.
    /// </summary>
    public static class EdgePalsAndroidBuild
    {
        public const string PackageName = "com.edgepals.game";
        public const string DevApkPath = "Builds/Android/EdgePals-dev.apk";
        public const string ReleaseAabPath = "Builds/Android/EdgePals-release.aab";
        public const string ReleaseCheckApkPath = "Builds/Android/EdgePals-release-check.apk";
        public const string WindowsPerfPath = "Builds/WindowsPerf/EdgePals.exe";
        private const string GraphicsDefaultPipeline = "Assets/Settings/EdgePals_Medium_RPAsset.asset";

        [MenuItem("Tools/EdgePals/Build/Configure Android Player Settings", priority = 100)]
        public static void ConfigureAndroid()
        {
            NamedBuildTarget android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // Google Play only accepts recent target APIs; "Auto" builds against the newest SDK
            // installed with Unity. Minimum stays at Android 7.1 (API 25) - the Vivo Y20 runs 10+.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            // The template's PC pipeline asset was the graphics default, so its renderer's shader
            // variants (SSAO and more) were compiled into every build. The quality tiers each have
            // their own asset; the default is the Medium one.
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(GraphicsDefaultPipeline);
            if (pipeline != null && GraphicsSettings.defaultRenderPipeline != pipeline)
            {
                GraphicsSettings.defaultRenderPipeline = pipeline;
            }

            // P17: the version code always follows the version name (1.0.0 -> 10000).
            PlayerSettings.Android.bundleVersionCode = EdgePalsRelease.VersionCodeFor(PlayerSettings.bundleVersion);

            EdgePalsPhysicsSetup.Configure();
            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Android player settings: IL2CPP, ARM64, min API 25, target API auto (newest installed), " +
                      "ASTC, optimized frame pacing, managed stripping Medium (+ link.xml), engine code stripping, landscape.");
        }

        [MenuItem("Tools/EdgePals/Build/Android Dev APK (Vivo Y20 testing)", priority = 101)]
        public static void BuildDevApk()
        {
            BuildAndroid(DevApkPath, false,
                BuildOptions.Development | BuildOptions.ConnectWithProfiler | BuildOptions.AllowDebugging);
        }

        [MenuItem("Tools/EdgePals/Build/Android Release AAB (Google Play)", priority = 102)]
        public static void BuildReleaseAab()
        {
            if (!ConfigureSigning())
            {
                Fail("Release signing is not set up. Set the environment variables EDGEPALS_KEYSTORE (path to the " +
                     ".keystore), EDGEPALS_KEYSTORE_PASS, EDGEPALS_KEY_ALIAS and EDGEPALS_KEY_PASS, then build again " +
                     "(DEVELOPMENT.md, 'Building for Android').");
                return;
            }

            BuildAndroid(ReleaseAabPath, true, BuildOptions.None);
        }

        /// <summary>
        /// A release (non-development) APK signed with the debug key: shows the real install size and
        /// runs without the development player's overhead. For measuring only, never for upload.
        /// </summary>
        [MenuItem("Tools/EdgePals/Build/Android Release APK (size check, debug key)", priority = 103)]
        public static void BuildReleaseCheckApk()
        {
            BuildAndroid(ReleaseCheckApkPath, false, BuildOptions.None);
        }

        [MenuItem("Tools/EdgePals/Build/Windows Perf Build (PC profiling)", priority = 110)]
        public static void BuildWindowsPerf()
        {
            EdgePalsShaderWarmupBuilder.Build();
            EdgePalsShaderStripper.ResetCounts();
            var options = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = WindowsPerfPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development
            };

            Finish(BuildPipeline.BuildPlayer(options), "windows_perf", WindowsPerfPath);
        }

        private static void BuildAndroid(string path, bool appBundle, BuildOptions options)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Fail("Android Build Support is not installed for this Unity version. Unity Hub > Installs > 6000.3.23f1 > " +
                     "Add modules > Android Build Support (with OpenJDK and Android SDK & NDK Tools).");
                return;
            }

            ConfigureAndroid();
            if ((options & BuildOptions.Development) == 0)
            {
                // P17: release builds never send diagnostics or analytics from children's phones.
                EdgePalsRelease.DisablePlayerDataCollection();
            }

            EdgePalsShaderWarmupBuilder.Build();
            EdgePalsShaderStripper.ResetCounts();
            EditorUserBuildSettings.buildAppBundle = appBundle;
            if (!appBundle)
            {
                // Device testing: the debug key, so the APK installs with adb straight away.
                PlayerSettings.Android.useCustomKeystore = false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var buildOptions = new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = options
            };

            string reportName = appBundle ? "android_release_aab"
                : path == ReleaseCheckApkPath ? "android_release_check_apk" : "android_dev_apk";
            Finish(BuildPipeline.BuildPlayer(buildOptions), reportName, path);
        }

        private static bool ConfigureSigning()
        {
            string keystore = Environment.GetEnvironmentVariable("EDGEPALS_KEYSTORE");
            string storePass = Environment.GetEnvironmentVariable("EDGEPALS_KEYSTORE_PASS");
            string alias = Environment.GetEnvironmentVariable("EDGEPALS_KEY_ALIAS");
            string keyPass = Environment.GetEnvironmentVariable("EDGEPALS_KEY_PASS");
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore) || string.IsNullOrEmpty(storePass) ||
                string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(keyPass))
            {
                return false;
            }

            // Set for this build only; the passwords are not written to ProjectSettings by Unity.
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = keyPass;
            return true;
        }

        private static string[] Scenes()
        {
            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    scenes.Add(scene.path);
                }
            }

            return scenes.ToArray();
        }

        private static void Finish(BuildReport report, string name, string path)
        {
            Debug.Log("[EdgePals] Build " + name + ": " + report.summary.result + " (" + report.summary.totalErrors + " errors) -> " + path);
            if (report.summary.result == BuildResult.Succeeded)
            {
                EdgePalsBuildReport.Write(report, name, path);
            }
            else if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }

        private static void Fail(string message)
        {
            Debug.LogError("[EdgePals] " + message);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
