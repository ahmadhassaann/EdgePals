using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Core
{
    /// <summary>
    /// The single entry point of EdgePals.
    ///
    /// Lives on one GameObject in the Bootstrap scene and is responsible for:
    ///   1. applying device/performance settings,
    ///   2. creating the long-lived services and registering them in <see cref="ServiceLocator"/>,
    ///   3. handing control to the first real scene.
    ///
    /// It survives scene loads via DontDestroyOnLoad and destroys any duplicate that
    /// appears if the Bootstrap scene is ever loaded twice.
    ///
    /// Gameplay code must never create services itself; it resolves them from the
    /// ServiceLocator instead.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Startup and performance settings. Assign Assets/EdgePals/Data/GameConfig.asset.")]
        [SerializeField]
        private GameConfig config;

        [Header("Behaviour")]
        [Tooltip("When enabled, Bootstrap automatically loads the first scene from GameConfig. " +
                 "Turn off to inspect the boot sequence without leaving the scene.")]
        [SerializeField]
        private bool loadFirstSceneAutomatically = true;

        private static GameBootstrap _instance;

        private GameStateService _gameStateService;
        private SceneLoadService _sceneLoadService;
        private EdgePals.Session.SessionService _sessionService;
        private EdgePals.Progression.ProfileService _profileService;
        private EdgePals.Cosmetics.CosmeticsService _cosmeticsService;
        private SettingsService _settingsService;
        private SaveService _saveService;
        private DeviceTierService _deviceTierService;

        /// <summary>True once every service has been initialised and registered.</summary>
        public static bool IsReady { get; private set; }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                GameLog.Warning("A second GameBootstrap was found and destroyed.", this);
                Destroy(gameObject);
                return;
            }

            _instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            EnsureConfig();
            ApplyPerformanceSettings();
            CreateAndRegisterServices();

            // P16: frame pacing and screen sleep per scene, and the adaptive-quality guard.
            SceneManager.sceneLoaded += HandleSceneLoaded;
            FramePacer.Apply(SceneManager.GetActiveScene().name, _deviceTierService.CurrentTier);
            FrameRateGuard.Create(transform);
            ShaderWarmup.Run(config.ShaderWarmup);
            ReleaseFeatures.Configure(config.OnlineInReleaseBuilds);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            // P16: per-scene FPS / memory / load-time report in development builds (and in the
            // editor with -perfProbe). Compiled out of release builds.
            if (Debug.isDebugBuild && (!Application.isEditor || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-perfProbe") >= 0))
            {
                PerfProbe.Create(transform);
            }

            if (EdgePals.Session.PerfAutoRun.Requested)
            {
                PerfProbe.Create(transform);
                EdgePals.Session.PerfAutoRun.Create(transform);
            }

            if (InputProbe.Requested)
            {
                InputProbe.Create(transform);
            }
#endif

            IsReady = true;
            GameLog.Info("EdgePals bootstrap complete.");
        }

        private void Start()
        {
            if (!IsReady)
            {
                // This instance was a duplicate and is already being destroyed.
                return;
            }

            string activeScene = SceneManager.GetActiveScene().name;
            if (activeScene != SceneCatalog.Bootstrap)
            {
                // Someone pressed Play directly in a gameplay scene. Services are live,
                // so development still works, but we must not yank them back to the menu.
                GameLog.Warning(
                    "GameBootstrap started in scene " + activeScene + " instead of " +
                    SceneCatalog.Bootstrap +
                    ". Services are running, but the first scene will not be loaded automatically.");
                return;
            }

            if (!loadFirstSceneAutomatically)
            {
                GameLog.Info("Automatic first-scene loading is disabled on this GameBootstrap.");
                return;
            }

            _gameStateService.ChangeState(GameState.Loading);
            _sceneLoadService.LoadScene(config.FirstSceneAfterBootstrap);
        }

        private void OnDestroy()
        {
            if (_instance != this)
            {
                return;
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ShutdownServices();
            _instance = null;
            IsReady = false;
        }

        /// <summary>
        /// The player's save file - except in a P16 performance run, which plays with a throwaway
        /// profile so it never adds races and coins to the real one.
        /// </summary>
        private string SaveFileName()
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (EdgePals.Session.PerfAutoRun.Requested)
            {
                return "edgepals_perfrun_save.json";
            }
#endif
            return config.SaveFileName;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            FramePacer.Apply(scene.name, _deviceTierService != null ? _deviceTierService.CurrentTier : DeviceTier.Medium);
        }

        /// <summary>Android may kill the process after a pause, so progress is flushed here.</summary>
        private void OnApplicationPause(bool isPaused)
        {
            if (!isPaused || !IsReady)
            {
                return;
            }

            _saveService?.Save();
            _settingsService?.Save();
        }

        private void OnApplicationQuit()
        {
            if (!IsReady)
            {
                return;
            }

            _saveService?.Save();
            _settingsService?.Save();
        }

        /// <summary>
        /// Falls back to a default configuration so a missing asset reference produces a
        /// clear warning and a playable game instead of a NullReferenceException.
        /// </summary>
        private void EnsureConfig()
        {
            if (config != null)
            {
                return;
            }

            GameLog.Warning(
                "No GameConfig assigned on GameBootstrap. Using built-in defaults. " +
                "Assign Assets/EdgePals/Data/GameConfig.asset in the Bootstrap scene.",
                this);
            config = ScriptableObject.CreateInstance<GameConfig>();
        }

        private void ApplyPerformanceSettings()
        {
            if (config.DisableVSync)
            {
                // targetFrameRate is ignored while VSync is on.
                QualitySettings.vSyncCount = 0;
            }

            // P16: the frame rate and screen sleep are set per scene by the FramePacer (Low tier:
            // a steady 30 everywhere; otherwise the race and menu targets below).
            FramePacer.Configure(config.TargetFrameRate, config.MenuFrameRate, config.LowTierFrameRate, config.KeepScreenAwake);
            Application.targetFrameRate = config.TargetFrameRate;

            GameLog.Info(
                "Target frame rate " + config.TargetFrameRate + " in races, " + config.MenuFrameRate + " in menus, " +
                config.LowTierFrameRate + " on Low tier (vSyncCount " + QualitySettings.vSyncCount + ").");
        }

        private void CreateAndRegisterServices()
        {
            _gameStateService = new GameStateService();
            _settingsService = new SettingsService();
            _deviceTierService = new DeviceTierService();
            _saveService = new SaveService(SaveFileName());

            // The scene loader needs a coroutine host, so it rides on this persistent object.
            _sceneLoadService = gameObject.AddComponent<SceneLoadService>();

            // Order matters: settings and save data must be ready before any scene
            // that reads them is allowed to load.
            _gameStateService.Initialize();
            _settingsService.Initialize();
            _deviceTierService.Initialize();
            _saveService.Initialize();
            _sceneLoadService.Initialize();

            ServiceLocator.Register<IGameStateService>(_gameStateService);
            ServiceLocator.Register<ISettingsService>(_settingsService);
            ServiceLocator.Register<IDeviceTierService>(_deviceTierService);
            ServiceLocator.Register<ISaveService>(_saveService);
            ServiceLocator.Register<ISceneLoadService>(_sceneLoadService);

            // P08: cups, single races and Endless runs, carried across scene loads.
            _sessionService = new EdgePals.Session.SessionService(config.SessionCatalog);
            _sessionService.Initialize();
            ServiceLocator.Register(_sessionService);
            if (config.SessionCatalog != null)
            {
                ServiceLocator.Register(config.SessionCatalog);
            }

            // P10: progression, wardrobe and languages, used by every menu and race.
            _profileService = new EdgePals.Progression.ProfileService(_saveService, config.PetCatalog);
            _profileService.Initialize();
            ServiceLocator.Register(_profileService);
            _cosmeticsService = new EdgePals.Cosmetics.CosmeticsService(config.CosmeticCatalog, _profileService);
            _cosmeticsService.Initialize();
            ServiceLocator.Register(_cosmeticsService);
            if (config.Localization != null)
            {
                ServiceLocator.Register(new EdgePals.UI.LocalizationService(config.Localization, _settingsService.LanguageCode));
            }

            // P13: music and sound, kept across scenes.
            EdgePals.Audio.AudioService.Ensure(config.SessionCatalog != null ? config.SessionCatalog.Audio : null);

            if (config.LoadingOverlay != null)
            {
                Instantiate(config.LoadingOverlay, transform);
            }

            _sceneLoadService.SceneLoadCompleted += OnSceneLoadCompleted;
        }

        private void ShutdownServices()
        {
            if (_sceneLoadService != null)
            {
                _sceneLoadService.SceneLoadCompleted -= OnSceneLoadCompleted;
            }

            // Reverse of the initialisation order: save data is flushed before the
            // systems that might still be writing to it are torn down.
            _cosmeticsService?.Shutdown();
            _profileService?.Shutdown();
            _sessionService?.Shutdown();
            _sceneLoadService?.Shutdown();
            _saveService?.Shutdown();
            _deviceTierService?.Shutdown();
            _settingsService?.Shutdown();
            _gameStateService?.Shutdown();

            ServiceLocator.Clear();
        }

        /// <summary>
        /// Keeps the high-level game state in step with whichever scene is now active,
        /// so individual scenes do not each have to remember to set it.
        /// </summary>
        private void OnSceneLoadCompleted(SceneId sceneId)
        {
            switch (sceneId)
            {
                case SceneId.MainMenu:
                    _gameStateService.ChangeState(GameState.MainMenu);
                    break;
                case SceneId.PetSelection:
                    _gameStateService.ChangeState(GameState.PetSelection);
                    break;
                case SceneId.Race01:
                    _gameStateService.ChangeState(GameState.Racing);
                    break;
                case SceneId.Results:
                    _gameStateService.ChangeState(GameState.Results);
                    break;
                case SceneId.Bootstrap:
                    _gameStateService.ChangeState(GameState.Booting);
                    break;
            }
        }

        /// <summary>
        /// Clears the static instance when domain reload is disabled in Play Mode Options,
        /// which would otherwise leave a destroyed object cached here.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            IsReady = false;
        }
    }
}
