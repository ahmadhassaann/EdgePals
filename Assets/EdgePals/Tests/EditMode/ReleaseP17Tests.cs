using System.IO;
using EdgePals.Core;
using EdgePals.EditorTools.Build;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P17 release preparation: version code scheme, release-only features, no player data
    /// collection switched on, icons assigned, credits complete with the font notices, and the
    /// privacy / online-safety wording. The asset checks need Tools > EdgePals > Release > Prepare
    /// Release to have been run once.
    /// </summary>
    public sealed class ReleaseP17Tests
    {
        [Test]
        public void VersionCode_FollowsTheVersionName()
        {
            Assert.AreEqual(10000, EdgePalsRelease.VersionCodeFor("1.0.0"));
            Assert.AreEqual(10203, EdgePalsRelease.VersionCodeFor("1.2.3"));
            Assert.AreEqual(10100, EdgePalsRelease.VersionCodeFor("1.1"));
            Assert.AreEqual(20000, EdgePalsRelease.VersionCodeFor("2.0.0"));
            Assert.Less(EdgePalsRelease.VersionCodeFor("1.0.9"), EdgePalsRelease.VersionCodeFor("1.1.0"));
            Assert.AreEqual(1, EdgePalsRelease.VersionCodeFor("banana"));
            Assert.AreEqual(1, EdgePalsRelease.VersionCodeFor(null));
        }

        [Test]
        public void Release_VersionAndIdentity()
        {
            Assert.AreEqual("EdgePals", PlayerSettings.productName);
            Assert.AreEqual(EdgePalsAndroidBuild.PackageName, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android));
            Assert.GreaterOrEqual(EdgePalsRelease.VersionCodeFor(PlayerSettings.bundleVersion), 10000, "Version 1.0.0 or later.");
        }

        [Test]
        public void OnlinePlay_StaysAvailableInTheEditorAndDevelopmentBuilds()
        {
            // Release builds (not debug) hide it unless GameConfig turns it on; the editor is a debug build.
            Assert.IsTrue(Debug.isDebugBuild);
            Assert.IsTrue(ReleaseFeatures.OnlinePlay);
        }

        [Test]
        public void NoPlayerDataCollection_IsSwitchedOn()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/UnityConnectSettings.asset")[0]);
            foreach (string path in new[]
                     {
                         "InsightsSettings.m_EngineDiagnosticsEnabled", "UnityAnalyticsSettings.m_Enabled", "UnityAdsSettings.m_Enabled",
                         "UnityPurchasingSettings.m_Enabled", "PerformanceReportingSettings.m_Enabled",
                         "CrashReportingSettings.m_EnableCloudDiagnosticsReporting"
                     })
            {
                SerializedProperty property = settings.FindProperty(path);
                Assert.IsNotNull(property, path);
                Assert.IsFalse(property.boolValue, path + " must be off for the children's release.");
            }
        }

        [Test]
        public void AppIcons_AreDrawnAndAssigned()
        {
            foreach (string path in new[]
                     {
                         EdgePalsAppIcons.BackgroundPath, EdgePalsAppIcons.ForegroundPath, EdgePalsAppIcons.LegacyPath, EdgePalsAppIcons.RoundPath
                     })
            {
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(path), path);
            }

            PlatformIcon[] adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            Assert.Greater(adaptive.Length, 0);
            foreach (PlatformIcon icon in adaptive)
            {
                Assert.IsNotNull(icon.GetTexture(0), "Adaptive background layer for " + icon.width + " px.");
                Assert.IsNotNull(icon.GetTexture(1), "Adaptive foreground layer for " + icon.width + " px.");
            }

            Assert.IsTrue(File.Exists(EdgePalsAppIcons.StoreFolder + "/StoreIcon_512.png"), "512 px Play Store icon.");
        }

        [Test]
        public void Credits_ListEveryPackAndTheFontNotices()
        {
            string credits = File.ReadAllText("Assets/EdgePals/UI/Menus/Credits.txt");
            string licences = File.ReadAllText("Assets/ThirdParty/LICENSES.md");
            int packs = 0;
            foreach (string line in licences.Split('\n'))
            {
                if (line.StartsWith("|") && !line.StartsWith("| Pack") && !line.StartsWith("|---"))
                {
                    packs++;
                    string pack = line.Split('|')[1].Trim();
                    StringAssert.Contains(pack, credits);
                }
            }

            Assert.Greater(packs, 10, "Every licences row is credited.");
            StringAssert.Contains("Copyright 2016 The Fredoka Project Authors", credits);
            StringAssert.Contains("Red Hat, Inc.", credits);
            StringAssert.Contains("SIL Open Font License", credits);
            StringAssert.DoesNotContain("by as listed", credits);
        }

        [Test]
        public void Strings_PrivacyAndOnlineSafetyWording()
        {
            string english = File.ReadAllText("Assets/EdgePals/UI/Localization/Strings_en.asset");
            StringAssert.Contains("menu.parent.privacy.online", english);
            StringAssert.Contains("never tell anyone your name", english);
            StringAssert.DoesNotContain("Online play (coming soon)", english);
        }
    }
}
