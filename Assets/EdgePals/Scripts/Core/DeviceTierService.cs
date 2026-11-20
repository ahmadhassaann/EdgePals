using System;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// Chooses Low / Medium / High from the device's memory and applies the matching quality
    /// level. The player's override is a plain setting, so it lives in PlayerPrefs.
    ///
    /// Memory is the most reliable cheap signal on Android: the Vivo Y20 class reports about
    /// 3.7 GB, and phones that can afford shadows and MSAA almost always have 6 GB or more.
    /// GPU names and benchmarks are far less predictable across vendors.
    /// </summary>
    public sealed class DeviceTierService : IDeviceTierService
    {
        private const string OverrideKey = "edgepals.settings.deviceTierOverride";
        private const int NoOverride = -1;

        // P16: the automatic tier is capped here after the frame-rate guard found the device too
        // slow for it (for example a phone that runs hot), so later launches start lower.
        private const string AutoCapKey = "edgepals.settings.deviceTierAutoCap";

        /// <summary>At or below this much system RAM (MB) a device is Low tier.</summary>
        public const int LowTierMaxMemoryMb = 4608;

        /// <summary>At or below this much system RAM (MB) a device is Medium tier.</summary>
        public const int MediumTierMaxMemoryMb = 6656;

        /// <summary>Below this much dedicated video memory (MB) a desktop GPU is capped at Medium.</summary>
        public const int HighTierMinGraphicsMemoryMb = 1024;

        private static readonly string[] TierQualityNames = { "Low", "Medium", "High" };

        private int _overrideValue = NoOverride;

        public DeviceTier CurrentTier { get; private set; }

        public DeviceTier DetectedTier { get; private set; }

        public bool IsAutomatic => _overrideValue == NoOverride;

        public event Action<DeviceTier> TierChanged;

        public void Initialize()
        {
            DetectedTier = Detect();
            int cap = PlayerPrefs.GetInt(AutoCapKey, (int)DeviceTier.High);
            if (cap >= (int)DeviceTier.Low && cap < (int)DetectedTier)
            {
                DetectedTier = (DeviceTier)cap;
            }

            _overrideValue = PlayerPrefs.GetInt(OverrideKey, NoOverride);
            if (_overrideValue < NoOverride || _overrideValue > (int)DeviceTier.High)
            {
                _overrideValue = NoOverride;
            }

            CurrentTier = IsAutomatic ? DetectedTier : (DeviceTier)_overrideValue;
            ApplyQualityLevel(CurrentTier);

            GameLog.Info(
                "Device tier " + CurrentTier + (IsAutomatic ? " (detected" : " (override, detected " + DetectedTier) +
                ", RAM " + SystemInfo.systemMemorySize + " MB, VRAM " + SystemInfo.graphicsMemorySize + " MB).");
        }

        public void Shutdown()
        {
            TierChanged = null;
        }

        public void SetOverride(DeviceTier tier)
        {
            _overrideValue = (int)tier;
            PlayerPrefs.SetInt(OverrideKey, _overrideValue);
            PlayerPrefs.Save();
            ChangeTier(tier);
        }

        public void ClearOverride()
        {
            _overrideValue = NoOverride;
            PlayerPrefs.DeleteKey(OverrideKey);
            PlayerPrefs.Save();
            ChangeTier(DetectedTier);
        }

        public bool Demote()
        {
            if (!IsAutomatic || CurrentTier == DeviceTier.Low)
            {
                return false;
            }

            DeviceTier lower = CurrentTier - 1;
            DetectedTier = lower;
            PlayerPrefs.SetInt(AutoCapKey, (int)lower);
            PlayerPrefs.Save();
            GameLog.Info("Frame-rate guard: automatic graphics tier lowered to " + lower + ".");
            ChangeTier(lower);
            return true;
        }

        private void ChangeTier(DeviceTier tier)
        {
            if (tier == CurrentTier)
            {
                return;
            }

            CurrentTier = tier;
            ApplyQualityLevel(tier);
            GameLog.Info("Device tier changed to " + tier + ".");
            TierChanged?.Invoke(tier);
        }

        /// <summary>The hardware check. Pure apart from reading SystemInfo, so it is easy to reason about.</summary>
        public static DeviceTier Detect()
        {
            int memoryMb = SystemInfo.systemMemorySize;

            if (memoryMb <= LowTierMaxMemoryMb)
            {
                return DeviceTier.Low;
            }

            if (memoryMb <= MediumTierMaxMemoryMb)
            {
                return DeviceTier.Medium;
            }

            // Mobile GPUs share system memory and often report a small or meaningless VRAM
            // figure, so the video-memory cap only applies to desktop-class devices.
            if (!Application.isMobilePlatform && SystemInfo.graphicsMemorySize < HighTierMinGraphicsMemoryMb)
            {
                return DeviceTier.Medium;
            }

            return DeviceTier.High;
        }

        /// <summary>
        /// Switches Unity's quality level to the one named after the tier. Static so tooling
        /// (the debug overlay) can change tier in a scene started without the Bootstrap.
        /// </summary>
        public static void ApplyQualityLevel(DeviceTier tier)
        {
            int index = FindQualityIndex(tier);
            if (index < 0)
            {
                GameLog.Warning(
                    "No quality level named '" + TierQualityNames[(int)tier] + "'. Run Tools > EdgePals > " +
                    "Setup > Configure Quality Tiers.");
                return;
            }

            if (QualitySettings.GetQualityLevel() != index)
            {
                QualitySettings.SetQualityLevel(index, true);
            }
        }

        /// <summary>The tier whose quality level is currently active, or Medium if none matches.</summary>
        public static DeviceTier TierFromActiveQualityLevel()
        {
            string active = QualitySettings.names[QualitySettings.GetQualityLevel()];
            for (int i = 0; i < TierQualityNames.Length; i++)
            {
                if (active == TierQualityNames[i])
                {
                    return (DeviceTier)i;
                }
            }

            return DeviceTier.Medium;
        }

        private static int FindQualityIndex(DeviceTier tier)
        {
            string wanted = TierQualityNames[(int)tier];
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == wanted)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
