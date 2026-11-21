using System;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Session
{
    /// <summary>
    /// Holds the current <see cref="RaceSession"/> across scene loads and drives the flow:
    /// start a cup / single race / Endless run -> load the race scene with round N -> results ->
    /// next round or podium -> rewards -> menu (00_MASTER_PLAN.md section 3).
    ///
    /// Created and registered by <see cref="GameBootstrap"/>. When a race scene is played on its
    /// own in the editor (no bootstrap), <see cref="Ensure"/> creates one so the debug commands
    /// still work; scene changes then fall back to SceneManager.
    /// </summary>
    public sealed class SessionService : IGameService
    {
        private SessionCatalog _catalog;

        /// <summary>The session in progress, or null between sessions (and in a standalone race scene).</summary>
        public RaceSession Current { get; private set; }

        public SessionCatalog Catalog => _catalog;

        public event Action<RaceSession> SessionStarted;
        public event Action<RaceSession> SessionEnded;

        public SessionService(SessionCatalog catalog)
        {
            _catalog = catalog;
        }

        public void Initialize()
        {
        }

        public void Shutdown()
        {
            Current = null;
            SessionStarted = null;
            SessionEnded = null;
        }

        /// <summary>Provides the catalog later (a standalone race scene registers its own).</summary>
        public void SetCatalog(SessionCatalog catalog)
        {
            if (catalog != null)
            {
                _catalog = catalog;
            }
        }

        /// <summary>The registered service, creating and registering one if there is none.</summary>
        public static SessionService Ensure(SessionCatalog catalog = null)
        {
            if (ServiceLocator.TryGet(out SessionService service))
            {
                service.SetCatalog(catalog);
                return service;
            }

            service = new SessionService(catalog);
            service.Initialize();
            ServiceLocator.Register(service);
            return service;
        }

        // -----------------------------------------------------------------
        // Starting
        // -----------------------------------------------------------------

        /// <summary>Starts a Grand Prix cup at round 1.</summary>
        public bool StartCup(CupDefinition cup, string petId = null, AiSkillTier difficulty = AiSkillTier.Normal)
        {
            if (cup == null || cup.RoundCount == 0)
            {
                GameLog.Warning("StartCup: no cup, or a cup with no rounds.");
                return false;
            }

            return Begin(RaceSession.ForCup(cup, petId, difficulty));
        }

        public bool StartSingleRace(TrackDefinition track, string petId = null, AiSkillTier difficulty = AiSkillTier.Normal)
        {
            if (track == null)
            {
                GameLog.Warning("StartSingleRace: no track.");
                return false;
            }

            return Begin(RaceSession.ForSingleRace(track, petId, difficulty));
        }

        /// <summary>Starts an Endless run with a fresh seed (or the given one, for tests).</summary>
        public bool StartEndless(TrackDefinition endless, string petId = null, int? seed = null)
        {
            if (endless == null || !endless.IsEndless)
            {
                GameLog.Warning("StartEndless: no Endless track.");
                return false;
            }

            int runSeed = seed ?? unchecked(Environment.TickCount * 31 + 17);
            return Begin(RaceSession.ForEndless(endless, petId, runSeed));
        }

        /// <summary>P15: starts Puppy School, the tutorial, on its own short Meadow track.</summary>
        public bool StartTutorial(TrackDefinition track, string petId = null)
        {
            if (track == null)
            {
                GameLog.Warning("StartTutorial: no tutorial track in the session catalog.");
                return false;
            }

            return Begin(RaceSession.ForTutorial(track, petId));
        }

        /// <summary>P11: starts an online race (or cup) that the network layer has set up.</summary>
        public bool StartOnline(RaceSession session)
        {
            return session != null && session.Online != null && Begin(session);
        }

        private bool Begin(RaceSession session)
        {
            Current = session;
            GameLog.Info("Session started: " + Describe(session) + ".");
            SessionStarted?.Invoke(session);
            LoadRaceScene();
            return true;
        }

        // -----------------------------------------------------------------
        // Flow
        // -----------------------------------------------------------------

        /// <summary>After a round's results: the next round, or the end of the session.</summary>
        public void Continue()
        {
            if (Current == null)
            {
                return;
            }

            if (Current.AdvanceRound())
            {
                GameLog.Info("Next round: " + (Current.RoundIndex + 1) + " of " + Current.RoundCount + " - " +
                             (Current.CurrentTrack != null ? Current.CurrentTrack.DisplayName : "?") + ".");
                LoadRaceScene();
                return;
            }

            EndSession();
        }

        /// <summary>
        /// Clears the session and returns to the menu. Rewards are already banked race by race
        /// (and the trophy at the end of a cup) by SessionRaceFlow through the ProfileService.
        /// </summary>
        public void EndSession()
        {
            RaceSession ended = Current;
            Current = null;
            if (ended != null)
            {
                Last = ended;
                GameLog.Info("Session ended: " + Describe(ended) + ", " + ended.RewardCoins + " Paw Coins earned.");
                SessionEnded?.Invoke(ended);
            }

            LoadMenu();
        }

        /// <summary>The session that ended most recently (for "Race Again").</summary>
        public RaceSession Last { get; private set; }

        /// <summary>After a race: open the Results scene (P10).</summary>
        public void ShowResults()
        {
            if (ServiceLocator.TryGet(out ISceneLoadService loader) && !loader.IsLoading && loader.LoadScene(SceneId.Results))
            {
                return;
            }

            SceneManager.LoadScene(SceneCatalog.Results);
        }

        /// <summary>
        /// "Race Again": the same mode, pet and difficulty again - the same track for a single
        /// race, a fresh Endless run, the whole cup again from round 1.
        /// </summary>
        public bool StartAgain()
        {
            RaceSession previous = Current ?? Last;
            if (previous == null)
            {
                return false;
            }

            Current = null;
            if (previous.IsTutorial)
            {
                return StartTutorial(previous.SingleTrack, previous.PlayerPetId);
            }

            switch (previous.Mode)
            {
                case GameModeType.Cup:
                    return StartCup(previous.Cup, previous.PlayerPetId, previous.Difficulty);
                case GameModeType.Endless:
                    return StartEndless(previous.EndlessTrack, previous.PlayerPetId);
                default:
                    return StartSingleRace(previous.SingleTrack, previous.PlayerPetId, previous.Difficulty);
            }
        }

        private static void LoadRaceScene()
        {
            if (ServiceLocator.TryGet(out ISceneLoadService loader) && !loader.IsLoading && loader.LoadScene(SceneId.Race01))
            {
                return;
            }

            SceneManager.LoadScene(SceneCatalog.Race01);
        }

        private static void LoadMenu()
        {
            if (ServiceLocator.TryGet(out ISceneLoadService loader) && !loader.IsLoading && loader.LoadScene(SceneId.MainMenu))
            {
                return;
            }

            // No bootstrap (a scene played on its own in the editor): the menu still works on its
            // own (P10), creating the services it needs.
            SceneManager.LoadScene(SceneCatalog.MainMenu);
        }

        public static string Describe(RaceSession session)
        {
            if (session == null)
            {
                return "none";
            }

            switch (session.Mode)
            {
                case GameModeType.Cup:
                    return "Grand Prix '" + (session.Cup != null ? session.Cup.DisplayName : "?") + "', round " +
                           (session.RoundIndex + 1) + " of " + session.RoundCount;
                case GameModeType.Endless:
                    return "Endless Adventure (seed " + session.RunSeed + ")";
                case GameModeType.SingleRace when session.IsTutorial:
                    return "Puppy School (tutorial)";
                default:
                    return "Single Race '" + (session.SingleTrack != null ? session.SingleTrack.DisplayName : "?") + "'";
            }
        }
    }
}
