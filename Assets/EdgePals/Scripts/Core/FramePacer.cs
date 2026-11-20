using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// P16 frame pacing, thermals and screen sleep, applied whenever a scene loads or the tier
    /// changes:
    ///   - Low tier (the Vivo Y20 class): a steady 30 FPS everywhere. A phone that can almost
    ///     manage 60 judders between 35 and 50 and runs hot; a locked 30 is smoother and cooler.
    ///   - Medium and High: the configured target (60) in races, and the menu target in menus.
    ///   - The screen never sleeps during a race; in menus the phone's own sleep setting applies.
    /// </summary>
    public static class FramePacer
    {
        public static int RaceFrameRate { get; private set; } = 60;
        public static int MenuFrameRate { get; private set; } = 60;
        public static int LowTierFrameRate { get; private set; } = 30;
        public static bool KeepScreenAwakeInRaces { get; private set; } = true;

        /// <summary>The frame rate asked for right now.</summary>
        public static int CurrentTarget { get; private set; } = 60;

        /// <summary>True while the current scene is a race.</summary>
        public static bool InRace { get; private set; }

        public static void Configure(int raceFrameRate, int menuFrameRate, int lowTierFrameRate, bool keepScreenAwakeInRaces)
        {
            RaceFrameRate = Mathf.Clamp(raceFrameRate, 30, 120);
            MenuFrameRate = Mathf.Clamp(menuFrameRate, 30, 120);
            LowTierFrameRate = Mathf.Clamp(lowTierFrameRate, 30, 120);
            KeepScreenAwakeInRaces = keepScreenAwakeInRaces;
        }

        public static void Apply(string sceneName, DeviceTier tier)
        {
            InRace = sceneName == SceneCatalog.Race01;
            CurrentTarget = tier == DeviceTier.Low ? LowTierFrameRate : InRace ? RaceFrameRate : MenuFrameRate;
            Application.targetFrameRate = CurrentTarget;
            Screen.sleepTimeout = InRace && KeepScreenAwakeInRaces ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }
    }
}
