using EdgePals.Core;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Settings (P10): big icon buttons that show their state in words - Music, Sounds,
    /// Vibration, Language, Graphics (Auto/Low/Medium/High), Left-handed (signature button
    /// on the left), How to play, Credits, and the Parents area (behind the adult gate).
    /// Simple settings live in PlayerPrefs through the SettingsService; nothing here touches
    /// progression.
    /// </summary>
    public sealed class SettingsScreen : MenuScreen
    {

        private HudButton _music;
        private HudButton _sounds;
        private HudButton _vibration;
        private HudButton _language;
        private HudButton _graphics;
        private HudButton _leftHanded;
        private HudButton _reduceMotion;
        private HudButton _largeHud;
        private HudButton _tapControls;

        protected override void OnAttach()
        {
            _music = Button("Grid/Music", ToggleMusic);
            _sounds = Button("Grid/Sounds", ToggleSounds);
            _vibration = Button("Grid/Vibration", ToggleVibration);
            _language = Button("Grid/Language", NextLanguage);
            _graphics = Button("Grid/Graphics", CycleGraphics);
            _leftHanded = Button("Grid/LeftHanded", ToggleLeftHanded);
            _reduceMotion = Button("Grid/ReduceMotion", ToggleReduceMotion);
            _largeHud = Button("Grid/LargeHud", ToggleLargeHud);
            _tapControls = Button("Grid/TapControls", ToggleTapControls);
            Button("Grid/Tutorial", StartTutorial);
            Button("Grid/HowTo", () => Router.Push("howto"));
            Button("Grid/Credits", () => Router.Push("credits"));
            Button("Grid/Parents", () => Router.Push("parentgate"));
            Button("Back", () => Router.Back());
            Ctx.Strings.LanguageChanged += Refresh;

            // P17: a release build with one finished language has nothing to switch to.
            if (Ctx.Strings.OfferedLanguageCount <= 1 && _language != null)
            {
                RemoveFromGrid(_language.transform);
                _language = null;
            }
        }

        /// <summary>Hides a tile and moves every later tile in the grid back one place, so no gap is left.</summary>
        private static void RemoveFromGrid(Transform tile)
        {
            Transform grid = tile.parent;
            int index = tile.GetSiblingIndex();
            Vector2 slot = ((RectTransform)tile).anchoredPosition;
            tile.gameObject.SetActive(false);
            for (int i = index + 1; i < grid.childCount; i++)
            {
                var next = grid.GetChild(i) as RectTransform;
                if (next == null || !next.gameObject.activeSelf)
                {
                    continue;
                }

                Vector2 nextSlot = next.anchoredPosition;
                next.anchoredPosition = slot;
                slot = nextSlot;
            }
        }

        private void OnDestroy()
        {
            if (Ctx != null && Ctx.Strings != null)
            {
                Ctx.Strings.LanguageChanged -= Refresh;
            }
        }

        protected override void OnShow(object argument)
        {
            Refresh();
        }

        protected override void OnResume()
        {
            Refresh();
        }

        private ISettingsService Settings => Ctx.Settings;

        public void ToggleMusic()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.MusicVolume = NextLevel(Settings.MusicVolume);
            Settings.Save();
            Refresh();
        }

        /// <summary>P13 volume steps (big buttons, not fiddly sliders): Loud, Medium, Quiet, Off, then Loud again.</summary>
        public static readonly float[] Levels = { 1f, 0.6f, 0.3f, 0f };

        public static float NextLevel(float volume)
        {
            for (int i = 0; i < Levels.Length; i++)
            {
                if (volume >= Levels[i] - 0.05f)
                {
                    return Levels[(i + 1) % Levels.Length];
                }
            }

            return Levels[0];
        }

        private static string LevelKey(float volume)
        {
            return volume >= 0.95f ? "loud" : volume >= 0.55f ? "medium" : volume > 0.01f ? "quiet" : "off";
        }

        public void ToggleSounds()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.SfxVolume = NextLevel(Settings.SfxVolume);
            Settings.Save();
            Refresh();
        }

        public void ToggleVibration()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.VibrationEnabled = !Settings.VibrationEnabled;
            Settings.Save();
            Refresh();
        }

        public void ToggleLeftHanded()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.LeftHanded = !Settings.LeftHanded;
            Settings.Save();
            Refresh();
        }

        /// <summary>Switches to the next language right away; every text on screen follows.</summary>
        /// <summary>P15: no shakes, flashes, slow motion or camera swings.</summary>
        public void ToggleReduceMotion()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.ReduceMotion = !Settings.ReduceMotion;
            Settings.Save();
            Refresh();
        }

        public void ToggleLargeHud()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.LargeHud = !Settings.LargeHud;
            Settings.Save();
            Refresh();
        }

        public void ToggleTapControls()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.TapControls = !Settings.TapControls;
            Settings.Save();
            Refresh();
        }

        /// <summary>P15: replay Puppy School from Settings.</summary>
        public void StartTutorial()
        {
            MenuRoot.StartTutorial(Ctx);
        }

        public void NextLanguage()
        {
            string next = Ctx.Strings.NextLanguage();
            if (Settings != null)
            {
                Settings.LanguageCode = next;
                Settings.Save();
            }

            Ctx.Strings.SetLanguage(next);
        }

        /// <summary>Auto, then Low, Medium, High, and back to Auto.</summary>
        public void CycleGraphics()
        {
            IDeviceTierService tiers = Ctx.Tiers;
            if (tiers == null)
            {
                return;
            }

            if (tiers.IsAutomatic)
            {
                tiers.SetOverride(DeviceTier.Low);
            }
            else if (tiers.CurrentTier == DeviceTier.High)
            {
                tiers.ClearOverride();
            }
            else
            {
                tiers.SetOverride(tiers.CurrentTier + 1);
            }

            Refresh();
        }

        private void Refresh()
        {
            bool has = Settings != null;
            _music.Interactable = has;
            _sounds.Interactable = has;
            _vibration.Interactable = has;
            _leftHanded.Interactable = has;
            _reduceMotion.Interactable = has;
            _largeHud.Interactable = has;
            _tapControls.Interactable = has;
            _graphics.Interactable = Ctx.Tiers != null;
            SetLabel(_music, T("menu.music." + (has ? LevelKey(Settings.MusicVolume) : "off")));
            SetLabel(_sounds, T("menu.sound." + (has ? LevelKey(Settings.SfxVolume) : "off")));
            SetLabel(_vibration, T(has && Settings.VibrationEnabled ? "menu.vibration.on" : "menu.vibration.off"));
            SetLabel(_leftHanded, T(has && Settings.LeftHanded ? "menu.lefthanded.on" : "menu.lefthanded.off"));
            SetLabel(_reduceMotion, T(has && Settings.ReduceMotion ? "menu.reducemotion.on" : "menu.reducemotion.off"));
            SetLabel(_largeHud, T(has && Settings.LargeHud ? "menu.largehud.on" : "menu.largehud.off"));
            SetLabel(_tapControls, T(has && Settings.TapControls ? "menu.tapcontrols.on" : "menu.tapcontrols.off"));
            SetLabel(_language, Ctx.Strings.LanguageName(Ctx.Strings.LanguageCode));
            IDeviceTierService tiers = Ctx.Tiers;
            SetLabel(_graphics, T(tiers == null || tiers.IsAutomatic ? "hud.graphics.auto"
                : tiers.CurrentTier == DeviceTier.Low ? "hud.graphics.low"
                : tiers.CurrentTier == DeviceTier.Medium ? "hud.graphics.medium"
                : "hud.graphics.high"));
        }
    }
}
