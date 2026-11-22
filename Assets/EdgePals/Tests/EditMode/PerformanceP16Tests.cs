using EdgePals.Core;
using EdgePals.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P16 without a device: frame pacing per scene and tier, tier demotion rules, the physics
    /// layers and collision matrix, the shader warm-up asset and the stripping file.
    /// </summary>
    public sealed class PerformanceP16Tests
    {
        private const string OverrideKey = "edgepals.settings.deviceTierOverride";
        private const string CapKey = "edgepals.settings.deviceTierAutoCap";

        [Test]
        public void FramePacer_LowTierIsLockedAt30_OthersUseRaceAndMenuTargets()
        {
            int before = Application.targetFrameRate;
            try
            {
                FramePacer.Configure(60, 45, 30, true);
                FramePacer.Apply(SceneCatalog.Race01, DeviceTier.Low);
                Assert.AreEqual(30, Application.targetFrameRate);
                Assert.IsTrue(FramePacer.InRace);
                Assert.AreEqual(SleepTimeout.NeverSleep, Screen.sleepTimeout, "The screen stays on in a race.");

                FramePacer.Apply(SceneCatalog.MainMenu, DeviceTier.Low);
                Assert.AreEqual(30, Application.targetFrameRate, "Low tier menus are capped at 30 (battery, heat).");
                Assert.AreEqual(SleepTimeout.SystemSetting, Screen.sleepTimeout, "Menus follow the phone's own sleep setting.");

                FramePacer.Apply(SceneCatalog.Race01, DeviceTier.High);
                Assert.AreEqual(60, Application.targetFrameRate);
                FramePacer.Apply(SceneCatalog.MainMenu, DeviceTier.Medium);
                Assert.AreEqual(45, Application.targetFrameRate);
            }
            finally
            {
                FramePacer.Configure(60, 60, 30, true);
                Application.targetFrameRate = before;
            }
        }

        [Test]
        public void Demote_StepsTheAutomaticTierDown_ButNeverAHandPickedTier()
        {
            int savedOverride = PlayerPrefs.GetInt(OverrideKey, -1);
            int savedCap = PlayerPrefs.GetInt(CapKey, (int)DeviceTier.High);
            int quality = QualitySettings.GetQualityLevel();
            try
            {
                PlayerPrefs.DeleteKey(CapKey);
                var tiers = new DeviceTierService();
                tiers.Initialize();
                tiers.SetOverride(DeviceTier.High);
                Assert.IsFalse(tiers.Demote(), "A tier chosen in Settings is never changed automatically.");
                Assert.AreEqual(DeviceTier.High, tiers.CurrentTier);

                tiers.ClearOverride();
                tiers.SetOverride(DeviceTier.Medium);
                tiers.ClearOverride();
                if (tiers.CurrentTier == DeviceTier.Low)
                {
                    Assert.IsFalse(tiers.Demote(), "Low is the floor.");
                    return;
                }

                DeviceTier start = tiers.CurrentTier;
                Assert.IsTrue(tiers.Demote());
                Assert.AreEqual(start - 1, tiers.CurrentTier);
                Assert.IsTrue(tiers.IsAutomatic, "Still shown as Auto in Settings.");

                var nextLaunch = new DeviceTierService();
                nextLaunch.Initialize();
                Assert.LessOrEqual((int)nextLaunch.CurrentTier, (int)start - 1, "The lower tier is remembered for later launches.");
            }
            finally
            {
                if (savedOverride < 0)
                {
                    PlayerPrefs.DeleteKey(OverrideKey);
                }
                else
                {
                    PlayerPrefs.SetInt(OverrideKey, savedOverride);
                }

                PlayerPrefs.SetInt(CapKey, savedCap);
                PlayerPrefs.Save();
                QualitySettings.SetQualityLevel(quality, true);
            }
        }

        [Test]
        public void PhysicsLayers_OnlyPetsMeetTrackTriggers()
        {
            int racer = LayerMask.NameToLayer(PhysicsLayers.RacerName);
            int trigger = LayerMask.NameToLayer(PhysicsLayers.TrackTriggerName);
            Assert.GreaterOrEqual(racer, 0, "Run Tools > EdgePals > Build > Configure Physics Layers.");
            Assert.GreaterOrEqual(trigger, 0);
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(racer, trigger), "Pets must hit track triggers.");
            Assert.IsTrue(Physics.GetIgnoreLayerCollision(racer, racer), "Pets never test against each other.");
            Assert.IsTrue(Physics.GetIgnoreLayerCollision(trigger, trigger), "Coins never test against obstacles.");
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(racer, 0), "Default still collides (safety net).");
            Assert.LessOrEqual(Time.maximumDeltaTime, 0.1f + 1e-4f, "No physics catch-up cascade after a long frame.");
        }

        [Test]
        public void ShaderWarmup_AndLinkFile_AreInPlace()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/EdgePals/Data/GameConfig.asset");
            Assert.IsNotNull(config);
            Assert.IsNotNull(config.ShaderWarmup, "Run Tools > EdgePals > Build > Build Shader Warm-up.");
            Assert.Greater(config.ShaderWarmup.variantCount, 5);
            Assert.IsTrue(System.IO.File.Exists("Assets/EdgePals/link.xml"), "Medium stripping needs the link.xml.");
            StringAssert.Contains("EdgePals.Runtime", System.IO.File.ReadAllText("Assets/EdgePals/link.xml"));
            Assert.AreEqual(30, config.LowTierFrameRate, "Low tier is locked at 30 FPS by default.");
        }
    }
}
