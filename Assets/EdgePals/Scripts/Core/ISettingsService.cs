using System;

namespace EdgePals.Core
{
    /// <summary>
    /// Lightweight player preferences: audio, haptics and language.
    ///
    /// These are non-critical values, so PlayerPrefs is an acceptable backing store
    /// here. Actual progression belongs in <see cref="ISaveService"/>.
    /// </summary>
    public interface ISettingsService : IGameService
    {
        /// <summary>Music volume, 0..1.</summary>
        float MusicVolume { get; set; }

        /// <summary>Sound effect volume, 0..1.</summary>
        float SfxVolume { get; set; }

        bool VibrationEnabled { get; set; }

        /// <summary>Two-letter language code used by the future localisation system.</summary>
        string LanguageCode { get; set; }

        /// <summary>Mirror the race HUD: signature button and power-ups on the left (P10).</summary>
        bool LeftHanded { get; set; }

        /// <summary>P15: no camera shakes, screen flashes, slow-motion or camera orbit (comfort / sensitive players).</summary>
        bool ReduceMotion { get; set; }

        /// <summary>P15: the race HUD drawn larger.</summary>
        bool LargeHud { get; set; }

        /// <summary>P15: on-screen buttons for left, right, jump and slide (instead of / as well as swipes).</summary>
        bool TapControls { get; set; }

        /// <summary>Raised whenever any setting changes, so audio/UI can react.</summary>
        event Action SettingsChanged;

        /// <summary>Flushes pending changes to disk.</summary>
        void Save();

        void ResetToDefaults();
    }
}
