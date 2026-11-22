using EdgePals.Core;
using EdgePals.Race;
using EdgePals.Session;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EdgePals.UI
{
    /// <summary>
    /// The pause button and the pause menu (Resume, Restart, Settings, Quit), with a small
    /// settings page (music, sounds, graphics). Pausing goes through <see cref="RacePause"/>
    /// (time scale 0), so the race clock and every timer stop together. The game also pauses
    /// itself when the app loses focus mid-race, and Escape / Android Back toggles the menu.
    /// Online (P11) the race cannot stop for one phone: the menu opens over the running race,
    /// Restart is hidden, and Quit leaves the room (a computer pet takes over the pet).
    /// </summary>
    public sealed class PauseWidget : HudWidget
    {
        [Tooltip("The round pause button in the corner.")]
        [SerializeField]
        private HudButton pauseButton;

        [Tooltip("The pause menu (on its own overlay canvas), inactive until paused.")]
        [SerializeField]
        private GameObject menu;

        [Tooltip("Main page of the menu.")]
        [SerializeField]
        private GameObject mainPage;

        [Tooltip("Settings page of the menu.")]
        [SerializeField]
        private GameObject settingsPage;

        [Tooltip("The 'Leave the race?' page with a tick and a cross.")]
        [SerializeField]
        private GameObject confirmPage;

        [SerializeField] private HudButton confirmYes;
        [SerializeField] private HudButton confirmNo;

        [Tooltip("'Paused' title.")]
        [SerializeField]
        private TMP_Text title;

        [Header("Main page")]
        [SerializeField] private HudButton resumeButton;
        [SerializeField] private HudButton restartButton;
        [SerializeField] private HudButton settingsButton;
        [SerializeField] private HudButton quitButton;

        [Header("Settings page")]
        [SerializeField] private HudButton musicButton;
        [SerializeField] private HudButton soundButton;
        [SerializeField] private HudButton graphicsButton;
        [SerializeField] private HudButton backButton;

        [Tooltip("Music volume used when music is switched back on.")]
        [SerializeField]
        [Range(0.1f, 1f)]
        private float musicOnVolume = 0.7f;

        private ISettingsService _settings;
        private IDeviceTierService _tiers;

        public bool MenuOpen => menu != null && menu.activeSelf;

        /// <summary>An online race: the clock never stops for one phone.</summary>
        private bool Online => Bound && Ctx.Manager.IsOnline;

        public void EditorSetup(HudButton pause, GameObject menuRoot, GameObject main, GameObject settings, TMP_Text titleText,
            HudButton[] mainButtons, HudButton[] settingsButtons, GameObject confirm, HudButton yes, HudButton no)
        {
            confirmPage = confirm;
            confirmYes = yes;
            confirmNo = no;
            pauseButton = pause;
            menu = menuRoot;
            mainPage = main;
            settingsPage = settings;
            title = titleText;
            resumeButton = mainButtons[0];
            restartButton = mainButtons[1];
            settingsButton = mainButtons[2];
            quitButton = mainButtons[3];
            musicButton = settingsButtons[0];
            soundButton = settingsButtons[1];
            graphicsButton = settingsButtons[2];
            backButton = settingsButtons[3];
        }

        protected override void OnBind()
        {
            ServiceLocator.TryGet(out _settings);
            ServiceLocator.TryGet(out _tiers);

            title.text = Ctx.Text("hud.paused");
            SetLabel(resumeButton, "hud.resume");
            SetLabel(restartButton, "hud.restart");
            SetLabel(settingsButton, "hud.settings");
            SetLabel(quitButton, "hud.quit");
            SetLabel(backButton, "hud.back");

            // Settings live in services created by the Bootstrap scene.
            settingsButton.Interactable = _settings != null || _tiers != null;

            pauseButton.Clicked += Pause;
            resumeButton.Clicked += Resume;
            restartButton.Clicked += Restart;
            settingsButton.Clicked += OpenSettings;
            quitButton.Clicked += AskQuit;
            confirmYes.Clicked += Quit;
            confirmNo.Clicked += CloseSettings;
            musicButton.Clicked += ToggleMusic;
            soundButton.Clicked += ToggleSound;
            graphicsButton.Clicked += CycleGraphics;
            backButton.Clicked += CloseSettings;
            menu.SetActive(false);
        }

        protected override void OnUnbind()
        {
            pauseButton.Clicked -= Pause;
            resumeButton.Clicked -= Resume;
            restartButton.Clicked -= Restart;
            settingsButton.Clicked -= OpenSettings;
            quitButton.Clicked -= AskQuit;
            confirmYes.Clicked -= Quit;
            confirmNo.Clicked -= CloseSettings;
            musicButton.Clicked -= ToggleMusic;
            soundButton.Clicked -= ToggleSound;
            graphicsButton.Clicked -= CycleGraphics;
            backButton.Clicked -= CloseSettings;
        }

        private bool CanPause => Bound && (Ctx.Manager.State == RaceState.Countdown || Ctx.Manager.State == RaceState.Racing);

        public void Pause()
        {
            if (!CanPause || MenuOpen)
            {
                return;
            }

            if (!Online)
            {
                RacePause.Pause();
            }

            menu.SetActive(true);
            restartButton.gameObject.SetActive(!Online);
            CloseSettings();
        }

        public void Resume()
        {
            menu.SetActive(false);
            if (RacePause.IsPaused)
            {
                RacePause.Resume();
            }
        }

        private void Restart()
        {
            Resume();
            if (Online)
            {
                return;
            }

            if (Ctx.Manager.IsEndless)
            {
                // Endless keeps per-run state (hearts, the tired pet) in the scene: a fresh scene
                // with the same session is the clean way to run it again.
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            Ctx.Manager.RestartRace();
        }

        /// <summary>Quit asks first (tick / cross), so a stray tap never ends a race.</summary>
        private void AskQuit()
        {
            mainPage.SetActive(false);
            settingsPage.SetActive(false);
            confirmPage.SetActive(true);
            title.text = Ctx.Text("hud.quit.ask");
        }

        private void Quit()
        {
            Resume();
            if (Online && ServiceLocator.TryGet(out IOnlineFlow flow))
            {
                // Leaving the room ends this phone's session; the others race on.
                flow.LeaveRoom();
                return;
            }

            if (ServiceLocator.TryGet(out SessionService sessions) && sessions.Current != null)
            {
                sessions.EndSession();
                return;
            }

            if (ServiceLocator.TryGet(out ISceneLoadService loader) && !loader.IsLoading && loader.LoadScene(SceneId.MainMenu))
            {
                return;
            }

            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void OpenSettings()
        {
            mainPage.SetActive(false);
            settingsPage.SetActive(true);
            title.text = Ctx.Text("hud.settings");
            RefreshSettingsLabels();
        }

        private void CloseSettings()
        {
            settingsPage.SetActive(false);
            confirmPage.SetActive(false);
            mainPage.SetActive(true);
            title.text = Ctx.Text("hud.paused");
        }

        private void ToggleMusic()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.MusicVolume = _settings.MusicVolume > 0f ? 0f : musicOnVolume;
            _settings.Save();
            RefreshSettingsLabels();
        }

        private void ToggleSound()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.SfxVolume = _settings.SfxVolume > 0f ? 0f : 1f;
            _settings.Save();
            RefreshSettingsLabels();
        }

        /// <summary>Auto, then Low, Medium, High, and back to Auto.</summary>
        private void CycleGraphics()
        {
            if (_tiers == null)
            {
                return;
            }

            if (_tiers.IsAutomatic)
            {
                _tiers.SetOverride(DeviceTier.Low);
            }
            else if (_tiers.CurrentTier == DeviceTier.High)
            {
                _tiers.ClearOverride();
            }
            else
            {
                _tiers.SetOverride(_tiers.CurrentTier + 1);
            }

            RefreshSettingsLabels();
        }

        private void RefreshSettingsLabels()
        {
            musicButton.Interactable = _settings != null;
            soundButton.Interactable = _settings != null;
            graphicsButton.Interactable = _tiers != null;
            SetLabel(musicButton, _settings != null && _settings.MusicVolume > 0f ? "hud.music.on" : "hud.music.off");
            SetLabel(soundButton, _settings != null && _settings.SfxVolume > 0f ? "hud.sound.on" : "hud.sound.off");

            string graphics = _tiers == null || _tiers.IsAutomatic ? "hud.graphics.auto"
                : _tiers.CurrentTier == DeviceTier.Low ? "hud.graphics.low"
                : _tiers.CurrentTier == DeviceTier.Medium ? "hud.graphics.medium"
                : "hud.graphics.high";
            SetLabel(graphicsButton, graphics);
        }

        private void SetLabel(HudButton button, string key)
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = Ctx.Text(key);
            }
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            bool canPause = CanPause;
            if (pauseButton.Interactable != canPause)
            {
                pauseButton.Interactable = canPause;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (MenuOpen)
                {
                    Resume();
                }
                else
                {
                    Pause();
                }
            }
        }

        /// <summary>A phone call or the home button mid-race: come back to the pause menu, not a crash into a crate.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (paused && !Online)
            {
                Pause();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isEditor && !Online)
            {
                Pause();
            }
        }
    }
}
