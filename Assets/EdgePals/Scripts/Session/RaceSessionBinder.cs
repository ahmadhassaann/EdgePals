using System.Collections.Generic;
using EdgePals.AI;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Endless;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Session
{
    /// <summary>
    /// Configures the race scene from the current <see cref="RaceSession"/> before anything
    /// starts: the round's track, the per-run seed, the rivals' difficulty, and the mode (an
    /// Endless run sends the rivals home and switches the hearts on). Without a session the
    /// scene keeps its own defaults, so Race01 still runs standalone for development.
    ///
    /// Pets: the <see cref="PetBench"/> (P10) seats the session's pet before this runs.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    [DisallowMultipleComponent]
    public sealed class RaceSessionBinder : MonoBehaviour
    {
        [Tooltip("Cups, modes, Endless track and AI profiles.")]
        [SerializeField]
        private SessionCatalog catalog;

        [Tooltip("The race director (track, seed).")]
        [SerializeField]
        private RaceDirector director;

        [Tooltip("The race manager (field, Endless mode).")]
        [SerializeField]
        private RaceManager manager;

        [Tooltip("The Endless rules (hearts). Enabled only for Endless sessions.")]
        [SerializeField]
        private EndlessRun endlessRun;

        /// <summary>The session this scene was set up for, or null (standalone).</summary>
        public RaceSession Session { get; private set; }

        public void Configure(SessionCatalog sessionCatalog, RaceDirector raceDirector, RaceManager raceManager, EndlessRun endless)
        {
            catalog = sessionCatalog;
            director = raceDirector;
            manager = raceManager;
            endlessRun = endless;
        }

        private void Awake()
        {
            SessionService service = SessionService.Ensure(catalog);
            if (catalog != null && !ServiceLocator.IsRegistered<SessionCatalog>())
            {
                ServiceLocator.Register(catalog);
            }

            Session = service.Current;
            EdgePals.Audio.AudioService.Ensure(catalog != null ? catalog.Audio : null);
            if (endlessRun != null)
            {
                endlessRun.enabled = Session != null && Session.Mode == GameModeType.Endless;
            }

            if (Session == null || director == null || manager == null)
            {
                return;
            }

            if (Session.CurrentTrack != null)
            {
                director.SetTrack(Session.CurrentTrack);
            }

            if (Session.Seeds == SeedPolicy.PerRun)
            {
                director.SetSeedOverride(Session.RunSeed);
            }

            // P11: every phone in the room builds the same track from the host's seed.
            if (Session.Online != null)
            {
                director.SetSeedOverride(SeedUtility.Combine(Session.Online.Seed, Session.RoundIndex, 11));
            }

            if (Session.Mode == GameModeType.Endless)
            {
                SetUpEndless();
            }
            else if (Session.IsTutorial)
            {
                SetUpTutorial();
            }
            else
            {
                SetUpFirstRealRace();
                ApplyDifficulty();
            }

            if (!Session.IsTutorial)
            {
                SetUpProgression();
                gameObject.AddComponent<EdgePals.Onboarding.PowerUpHints>();
            }

            GameLog.Info("Race scene set up for: " + SessionService.Describe(Session) + ".");
        }

        private void OnDestroy()
        {
            if (ServiceLocator.TryGet(out SessionCatalog registered) && ReferenceEquals(registered, catalog))
            {
                ServiceLocator.Unregister<SessionCatalog>();
            }
        }

        /// <summary>
        /// P12: golden paws (the ones already found stay hidden), this race's hunt letter, and
        /// the tracker that banks paws, letters, missions and pet XP when the race ends.
        /// </summary>
        private void SetUpProgression()
        {
            var profile = EdgePals.Progression.ProfileService.Ensure();
            EdgePals.Progression.ProgressionConfig config = profile.Progression;
            TrackDefinition track = director.TrackDefinition;
            string trackId = track != null ? track.TrackId : string.Empty;
            bool endless = Session.Mode == GameModeType.Endless;
            int paws = config != null && !endless ? config.GoldenPawsPerTrack : 0;
            int found = 0;
            for (int i = 0; i < paws; i++)
            {
                if (profile.HasSticker(EdgePals.Progression.StickerAlbum.PawStickerId(trackId, i)))
                {
                    found |= 1 << i;
                }
            }

            director.ConfigureSpecials(paws, found, endless ? -1 : profile.NextLetterForRace());
            gameObject.AddComponent<EdgePals.Progression.ProgressRaceTracker>().Setup(Session, trackId);
        }

        /// <summary>Endless is solo: the rivals are sent home before the race manager sets up the field.</summary>
        /// <summary>P15: Puppy School - the child's pet alone on the track, coached by the TutorialDirector.</summary>
        private void SetUpTutorial()
        {
            KeepOnlyThePlayer();
            director.ConfigureSpecials(0, 0, -1);
            gameObject.AddComponent<EdgePals.Onboarding.TutorialDirector>();
        }

        /// <summary>
        /// P15: the first real race after the tutorial (offline, not Endless) uses Easy bots and
        /// an extra-generous catch-up, so the first race against others is a happy one.
        /// </summary>
        private void SetUpFirstRealRace()
        {
            if (Session.IsOnline || Session.RoundIndex > 0 || (!Session.IsFirstRealRace && EdgePals.Progression.ProfileService.Ensure().FirstRealRaceDone))
            {
                return;
            }

            Session.IsFirstRealRace = true;
            Session.Difficulty = AiSkillTier.Easy;
            manager.CatchUpBoost = 2f;
            GameLog.Info("First real race: Easy rivals and extra catch-up.");
        }

        private void SetUpEndless()
        {
            KeepOnlyThePlayer();
            manager.SetEndless(true);
        }

        private void KeepOnlyThePlayer()
        {
            var soloField = new List<RaceParticipant>(1);
            IReadOnlyList<RaceParticipant> field = manager.Participants;
            for (int i = 0; i < field.Count; i++)
            {
                RaceParticipant participant = field[i];
                if (participant == null)
                {
                    continue;
                }

                // Asked of the racer itself: this runs before the participants' own Awake.
                var racer = participant.GetComponent<IRacer>();
                if (racer != null && racer.IsPlayerControlled)
                {
                    soloField.Add(participant);
                }
                else
                {
                    participant.gameObject.SetActive(false);
                }
            }

            manager.SetParticipants(soloField);
        }

        private void ApplyDifficulty()
        {
            if (catalog == null)
            {
                return;
            }

            var profile = catalog.ProfileFor(Session.Difficulty);
            IReadOnlyList<RaceParticipant> field = manager.Participants;
            for (int i = 0; i < field.Count; i++)
            {
                var ai = field[i] != null ? field[i].GetComponent<AiRunnerInput>() : null;
                if (ai != null)
                {
                    ai.SetProfile(profile);
                }
            }
        }
    }
}
