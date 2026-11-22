using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// The MainMenu scene's root (P10): makes sure every service the menus need exists (the
    /// bootstrap's, or stand-ins when the scene is played on its own), builds the
    /// <see cref="MenuContext"/>, puts the pets on the <see cref="MenuStage"/> and opens the
    /// home screen. Celebrates any pet unlocked during the last race.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class MenuRoot : MonoBehaviour
    {
        [Tooltip("Screen navigation.")]
        [SerializeField]
        private ScreenRouter router;

        [Tooltip("The 3D pet stage.")]
        [SerializeField]
        private MenuStage stage;

        [Tooltip("HUD theme (font, shapes, coins, medals, pet heads).")]
        [SerializeField]
        private HudTheme theme;

        [Tooltip("Menu icons.")]
        [SerializeField]
        private MenuTheme menuTheme;

        [Header("Data (used when the scene runs without the bootstrap)")]
        [SerializeField] private PetCatalog pets;
        [SerializeField] private SessionCatalog sessionCatalog;
        [SerializeField] private CosmeticCatalog cosmetics;
        [SerializeField] private LocalizationSet strings;
        [SerializeField] private EdgePals.Worlds.WorldCatalog worlds;

        [Tooltip("Licences and credits text.")]
        [SerializeField]
        private TextAsset credits;

        public MenuContext Context { get; private set; }

        public ScreenRouter Router => router;

        public void EditorSetup(ScreenRouter screenRouter, MenuStage menuStage, HudTheme hud, MenuTheme menu, PetCatalog petCatalog,
            SessionCatalog sessions, CosmeticCatalog wardrobe, LocalizationSet localization, TextAsset licences,
            EdgePals.Worlds.WorldCatalog worldCatalog)
        {
            worlds = worldCatalog;
            router = screenRouter;
            stage = menuStage;
            theme = hud;
            menuTheme = menu;
            pets = petCatalog;
            sessionCatalog = sessions;
            cosmetics = wardrobe;
            strings = localization;
            credits = licences;
        }

        private void Awake()
        {
            // A race left paused (quit from the pause menu) never carries into the menu.
            RacePause.Clear();
            Time.timeScale = 1f;

            ServiceLocator.TryGet(out ISettingsService settings);
            ServiceLocator.TryGet(out IDeviceTierService tiers);
            ProfileService profile = ProfileService.Ensure(pets);
            Context = new MenuContext
            {
                Theme = theme,
                Menu = menuTheme,
                Strings = LocalizationService.Ensure(strings),
                Profile = profile,
                Cosmetics = CosmeticsService.Ensure(cosmetics),
                Sessions = SessionService.Ensure(sessionCatalog),
                Catalog = sessionCatalog,
                Pets = profile.Pets != null ? profile.Pets : pets,
                Worlds = worlds,
                Settings = settings,
                Tiers = tiers,
                Stage = stage,
                Credits = credits
            };

            if (sessionCatalog != null && !ServiceLocator.IsRegistered<SessionCatalog>())
            {
                ServiceLocator.Register(sessionCatalog);
            }

            EdgePals.Audio.AudioService.Ensure(sessionCatalog != null ? sessionCatalog.Audio : null);
        }

        private void Start()
        {
            if (stage != null)
            {
                stage.Build(Context.Pets);
                PetDefinition selected = Context.Profile.SelectedPet;
                stage.ShowHome(selected != null ? selected.PetId : string.Empty);
            }

            router.Initialize(Context);

            // Back from an online race to the room (P11): reopen the lobby.
            if (EdgePals.Network.NetworkService.Existing != null && EdgePals.Network.NetworkService.Existing.Room != null)
            {
                router.Push("online");
            }

            // P15: a brand-new player goes straight to Puppy School (it can be skipped).
            if (ShouldAutoStartTutorial(Context) && StartTutorial(Context))
            {
                return;
            }

            CelebrateUnlocks();
        }

        /// <summary>
        /// P15: whether the menu starts Puppy School on its own for a player who has never done
        /// it. Null (the default) means "yes, except in batch mode": automated tests drive the
        /// menu with fresh profiles and must not be sent into the tutorial. Tests that check the
        /// first-launch behaviour set this to true.
        /// </summary>
        public static bool? AutoStartTutorialOverride { get; set; }

        private static bool ShouldAutoStartTutorial(MenuContext context)
        {
            bool allowed = AutoStartTutorialOverride ?? !Application.isBatchMode;
            return allowed && context.Profile != null && !context.Profile.TutorialDone &&
                   (EdgePals.Network.NetworkService.Existing == null || EdgePals.Network.NetworkService.Existing.Room == null);
        }

        /// <summary>Starts Puppy School with the selected pet (first launch, or Settings).</summary>
        public static bool StartTutorial(MenuContext context)
        {
            if (context == null || context.Sessions == null || context.Catalog == null || context.Catalog.TutorialTrack == null)
            {
                EdgePals.Utilities.GameLog.Warning("Puppy School is not built (no tutorial track in the session catalog).");
                return false;
            }

            PetDefinition pet = context.Profile != null ? context.Profile.SelectedPet : null;
            return context.Sessions.StartTutorial(context.Catalog.TutorialTrack, pet != null ? pet.PetId : null);
        }

        /// <summary>
        /// P12: everything earned while away (new pets and cups, level-ups, finished album
        /// pages, all missions done, the letter set) is celebrated one popup at a time.
        /// </summary>
        private void CelebrateUnlocks()
        {
            router.Navigated -= HandleNavigated;
            router.Navigated += HandleNavigated;
            Celebrations.ShowNext(router, Context);
        }

        private void HandleNavigated(MenuScreen top)
        {
            // The previous popup closed: the next one, if any.
            if (top != null && !top.IsPopup && Context.Profile.PendingCelebrations > 0)
            {
                Celebrations.ShowNext(router, Context);
            }
        }

        private void OnDestroy()
        {
            if (router != null)
            {
                router.Navigated -= HandleNavigated;
            }
        }
    }
}
