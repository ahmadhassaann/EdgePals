using System;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// PlayerPrefs-backed implementation of <see cref="ISettingsService"/>.
    /// Writes are buffered in memory; <see cref="Save"/> commits them.
    /// </summary>
    public sealed class SettingsService : ISettingsService
    {
        private const string MusicVolumeKey = "edgepals.settings.musicVolume";
        private const string SfxVolumeKey = "edgepals.settings.sfxVolume";
        private const string VibrationKey = "edgepals.settings.vibration";
        private const string LanguageKey = "edgepals.settings.language";
        private const string LeftHandedKey = "edgepals.settings.leftHanded";
        private const string ReduceMotionKey = "edgepals.settings.reduceMotion";
        private const string LargeHudKey = "edgepals.settings.largeHud";
        private const string TapControlsKey = "edgepals.settings.tapControls";

        private const float DefaultMusicVolume = 0.7f;
        private const float DefaultSfxVolume = 1f;
        private const bool DefaultVibration = true;
        private const string DefaultLanguage = "en";

        private float _musicVolume = DefaultMusicVolume;
        private float _sfxVolume = DefaultSfxVolume;
        private bool _vibrationEnabled = DefaultVibration;
        private string _languageCode = DefaultLanguage;
        private bool _leftHanded;
        private bool _reduceMotion;
        private bool _largeHud;
        private bool _tapControls;
        private bool _isDirty;

        public event Action SettingsChanged;

        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(clamped, _musicVolume))
                {
                    return;
                }

                _musicVolume = clamped;
                PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
                MarkChanged();
            }
        }

        public float SfxVolume
        {
            get => _sfxVolume;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(clamped, _sfxVolume))
                {
                    return;
                }

                _sfxVolume = clamped;
                PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
                MarkChanged();
            }
        }

        public bool VibrationEnabled
        {
            get => _vibrationEnabled;
            set
            {
                if (value == _vibrationEnabled)
                {
                    return;
                }

                _vibrationEnabled = value;
                PlayerPrefs.SetInt(VibrationKey, _vibrationEnabled ? 1 : 0);
                MarkChanged();
            }
        }

        public string LanguageCode
        {
            get => _languageCode;
            set
            {
                string safe = string.IsNullOrWhiteSpace(value) ? DefaultLanguage : value.Trim();
                if (string.Equals(safe, _languageCode, StringComparison.Ordinal))
                {
                    return;
                }

                _languageCode = safe;
                PlayerPrefs.SetString(LanguageKey, _languageCode);
                MarkChanged();
            }
        }

        public bool LeftHanded
        {
            get => _leftHanded;
            set
            {
                if (value == _leftHanded)
                {
                    return;
                }

                _leftHanded = value;
                PlayerPrefs.SetInt(LeftHandedKey, _leftHanded ? 1 : 0);
                MarkChanged();
            }
        }

        public bool ReduceMotion
        {
            get => _reduceMotion;
            set => SetFlag(ref _reduceMotion, value, ReduceMotionKey);
        }

        public bool LargeHud
        {
            get => _largeHud;
            set => SetFlag(ref _largeHud, value, LargeHudKey);
        }

        public bool TapControls
        {
            get => _tapControls;
            set => SetFlag(ref _tapControls, value, TapControlsKey);
        }

        private void SetFlag(ref bool field, bool value, string key)
        {
            if (value == field)
            {
                return;
            }

            field = value;
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            MarkChanged();
        }

        public void Initialize()
        {
            _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, DefaultMusicVolume));
            _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume));
            _vibrationEnabled = PlayerPrefs.GetInt(VibrationKey, DefaultVibration ? 1 : 0) == 1;
            _languageCode = PlayerPrefs.GetString(LanguageKey, DefaultLanguage);
            _leftHanded = PlayerPrefs.GetInt(LeftHandedKey, 0) == 1;
            _reduceMotion = PlayerPrefs.GetInt(ReduceMotionKey, 0) == 1;
            _largeHud = PlayerPrefs.GetInt(LargeHudKey, 0) == 1;
            _tapControls = PlayerPrefs.GetInt(TapControlsKey, 0) == 1;

            if (string.IsNullOrWhiteSpace(_languageCode))
            {
                _languageCode = DefaultLanguage;
            }

            _isDirty = false;
            GameLog.Info(
                $"Settings loaded (music {_musicVolume:0.00}, sfx {_sfxVolume:0.00}, " +
                $"vibration {_vibrationEnabled}, language '{_languageCode}').");
        }

        public void Shutdown()
        {
            Save();
            SettingsChanged = null;
        }

        public void Save()
        {
            if (!_isDirty)
            {
                return;
            }

            PlayerPrefs.Save();
            _isDirty = false;
        }

        public void ResetToDefaults()
        {
            MusicVolume = DefaultMusicVolume;
            SfxVolume = DefaultSfxVolume;
            VibrationEnabled = DefaultVibration;
            LanguageCode = DefaultLanguage;
            LeftHanded = false;
            ReduceMotion = false;
            LargeHud = false;
            TapControls = false;
            Save();
        }

        private void MarkChanged()
        {
            _isDirty = true;
            SettingsChanged?.Invoke();
        }
    }
}
