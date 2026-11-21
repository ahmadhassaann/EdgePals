using System;
using EdgePals.EditorTools.UI;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P17 release identity, in one command (also a batch entry point):
    /// <c>-executeMethod EdgePals.EditorTools.Build.EdgePalsRelease.Prepare</c>.
    ///
    /// - App name on the phone "EdgePals" (the Play title "EdgePals: Pet Racers" is set in Play Console),
    ///   company "EdgePals", package com.edgepals.game.
    /// - Version name <see cref="ReleaseVersion"/>; the version code is worked out from it on every
    ///   Android build (<see cref="VersionCodeFor"/>), so it can never go backwards by accident.
    /// - App icons drawn from Biscuit's face (<see cref="EdgePalsAppIcons"/>), assigned as the Android
    ///   adaptive, round and legacy icons.
    /// - No Unity splash: the game's own loading screen (logo + bar) is the first thing a child sees.
    /// - Rebuilds the string tables (privacy and online-safety wording) and the credits.
    /// </summary>
    public static class EdgePalsRelease
    {
        public const string ReleaseVersion = "1.0.0";
        public const string AppName = "EdgePals";
        public const string CompanyName = "EdgePals";

        [MenuItem("Tools/EdgePals/Release/Prepare Release (name, version, icons, credits)", priority = 140)]
        public static void Prepare()
        {
            PlayerSettings.productName = AppName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, EdgePalsAndroidBuild.PackageName);
            if (VersionCodeFor(PlayerSettings.bundleVersion) < VersionCodeFor(ReleaseVersion))
            {
                PlayerSettings.bundleVersion = ReleaseVersion;
            }

            PlayerSettings.Android.bundleVersionCode = VersionCodeFor(PlayerSettings.bundleVersion);

            // Unity 6 lets every licence turn the Unity splash off.
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.40f, 0.72f, 0.98f);

            DisablePlayerDataCollection();

            if (EdgePalsAppIcons.Generate())
            {
                AssignIcons();
            }

            // Strings, credits, the loading screen and every menu screen (with the logo art,
            // when Assets/EdgePals/Art/Logo/Logo_Wordmark.png exists).
            if (!EdgePalsMenuContent.BuildAll())
            {
                EdgePalsStrings.BuildAll();
                EdgePalsMenuScenes.BuildCredits();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Release prepared: " + AppName + " " + PlayerSettings.bundleVersion + " (code " +
                      PlayerSettings.Android.bundleVersionCode + "), icons, splash off, strings and credits rebuilt.");
        }

        /// <summary>
        /// Version code from a "major.minor.patch" name: 1.0.0 -> 10000, 1.2.3 -> 10203. Every
        /// upload to Play needs a higher code, so bump the patch (or more) for each upload.
        /// Returns 1 for a name it cannot read.
        /// </summary>
        public static int VersionCodeFor(string versionName)
        {
            string[] parts = (versionName ?? string.Empty).Split('.');
            if (parts.Length < 2)
            {
                return 1;
            }

            int major, minor, patch = 0;
            if (!int.TryParse(parts[0], out major) || !int.TryParse(parts[1], out minor) ||
                (parts.Length > 2 && !int.TryParse(parts[2], out patch)))
            {
                return 1;
            }

            minor = Math.Min(Math.Max(minor, 0), 99);
            patch = Math.Min(Math.Max(patch, 0), 99);
            return Math.Max(1, major * 10000 + minor * 100 + patch);
        }

        /// <summary>
        /// Unity 6.2+ projects send engine diagnostics (crashes, device info) from players' phones to
        /// Unity by default. A children's game that promises "no data leaves the phone" turns it off,
        /// together with the older Cloud Diagnostics, Analytics and Performance Reporting switches.
        /// Returns true when the project settings say nothing is collected.
        /// </summary>
        public static bool DisablePlayerDataCollection()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/UnityConnectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogError("[EdgePals] UnityConnectSettings.asset not found; check Project Settings > Services > Diagnostics by hand.");
                return false;
            }

            var settings = new SerializedObject(assets[0]);
            string[] switches =
            {
                "InsightsSettings.m_EngineDiagnosticsEnabled",
                "InsightsSettings.m_Enabled",
                "CrashReportingSettings.m_EnableCloudDiagnosticsReporting",
                "UnityAnalyticsSettings.m_Enabled",
                "UnityAdsSettings.m_Enabled",
                "UnityPurchasingSettings.m_Enabled",
                "PerformanceReportingSettings.m_Enabled"
            };
            bool allOff = true;
            foreach (string path in switches)
            {
                SerializedProperty property = settings.FindProperty(path);
                if (property == null)
                {
                    Debug.LogWarning("[EdgePals] Data switch '" + path + "' not found in this Unity version.");
                    allOff = false;
                    continue;
                }

                property.boolValue = false;
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return allOff;
        }

        private static void AssignIcons()
        {
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>(EdgePalsAppIcons.BackgroundPath);
            var foreground = AssetDatabase.LoadAssetAtPath<Texture2D>(EdgePalsAppIcons.ForegroundPath);
            var legacy = AssetDatabase.LoadAssetAtPath<Texture2D>(EdgePalsAppIcons.LegacyPath);
            var round = AssetDatabase.LoadAssetAtPath<Texture2D>(EdgePalsAppIcons.RoundPath);
            if (background == null || foreground == null || legacy == null || round == null)
            {
                Debug.LogError("[EdgePals] App icons were not imported; icons left unchanged.");
                return;
            }

            NamedBuildTarget android = NamedBuildTarget.Android;
            SetIcons(android, AndroidPlatformIconKind.Adaptive, background, foreground);
            SetIcons(android, AndroidPlatformIconKind.Round, round);
            SetIcons(android, AndroidPlatformIconKind.Legacy, legacy);

            // The default icon is used by other platforms and by the Windows test build.
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { legacy }, IconKind.Any);
        }

        private static void SetIcons(NamedBuildTarget target, PlatformIconKind kind, params Texture2D[] layers)
        {
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
            foreach (PlatformIcon icon in icons)
            {
                icon.SetTextures(layers);
            }

            PlayerSettings.SetPlatformIcons(target, kind, icons);
        }
    }
}
