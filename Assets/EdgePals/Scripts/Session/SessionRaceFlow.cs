using System;
using System.Collections.Generic;
using System.Text;
using EdgePals.Core;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EdgePals.Session
{
    /// <summary>What the session flow is showing after a race.</summary>
    public enum SessionScreen
    {
        None = 0,

        /// <summary>A cup round or single race just ended: podium and standings (5 s, or continue sooner).</summary>
        RoundResults = 1,

        /// <summary>The cup is over: overall podium and trophies.</summary>
        CupPodium = 2,

        /// <summary>An Endless run ended: distance, score, coins.</summary>
        EndlessResults = 3
    }

    /// <summary>
    /// What happens after a race in a session (P08, P10): record the round, bank the player's
    /// coins and stars in the profile (and the trophy when a cup ends), let the FINISH banner
    /// and confetti play for a moment - Enter, Space or a tap moves on sooner - then open the
    /// Results scene, which offers Next Round / Race Again / Menu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SessionRaceFlow : MonoBehaviour
    {
        [Tooltip("Seconds of finish celebration in the race scene before the Results scene opens.")]
        [SerializeField]
        [Range(0.5f, 10f)]
        private float celebrationSeconds = 3f;

        private RaceManager _manager;
        private SessionService _service;
        private float _timer;
        private bool _resultsRequested;

        public SessionScreen CurrentScreen { get; private set; }

        /// <summary>The finished race.</summary>
        public RaceResults Results { get; private set; }

        /// <summary>Raised when a race ends in a session (before the Results scene opens).</summary>
        public event Action<SessionScreen, RaceSession, RaceResults> ScreenShown;

        /// <summary>Open the Results scene now instead of waiting.</summary>
        public void ContinueNow()
        {
            _resultsRequested = true;
        }

        private void Start()
        {
            if (!ServiceLocator.TryGet(out _manager))
            {
                enabled = false;
                return;
            }

            ServiceLocator.TryGet(out _service);
            _manager.RaceCompleted += HandleRaceCompleted;
        }

        private void OnDestroy()
        {
            if (_manager != null)
            {
                _manager.RaceCompleted -= HandleRaceCompleted;
            }

            ScreenShown = null;
        }

        private void HandleRaceCompleted(RaceResults results)
        {
            RaceSession session = _service != null ? _service.Current : null;
            if (session == null)
            {
                return;
            }

            Results = results;
            session.RecordRound(results);

            // P15: Puppy School earns no rewards and has no results screen; it just counts as done.
            if (session.IsTutorial)
            {
                EdgePals.Progression.ProfileService.Ensure().MarkTutorialDone();
                CurrentScreen = SessionScreen.RoundResults;
                _timer = celebrationSeconds;
                _resultsRequested = false;
                GameLog.Info("Puppy School finished.");
                ScreenShown?.Invoke(CurrentScreen, session, results);
                return;
            }

            // Banked now, race by race, so nothing is lost if the app is closed on the results
            // (P12: the reward table, pet XP, stickers, missions; the cup trophy on the last round).
            EdgePals.Progression.ProgressRaceTracker.Bank(results, session);
            if (session.IsFirstRealRace)
            {
                EdgePals.Progression.ProfileService.Ensure().MarkFirstRealRaceDone();
            }

            CurrentScreen = session.Mode == GameModeType.Endless ? SessionScreen.EndlessResults
                : session.Mode == GameModeType.Cup && session.IsComplete ? SessionScreen.CupPodium
                : SessionScreen.RoundResults;
            _timer = celebrationSeconds;
            _resultsRequested = false;
            GameLog.Info(Describe(CurrentScreen, session, results));
            ScreenShown?.Invoke(CurrentScreen, session, results);
        }

        private void Update()
        {
            if (CurrentScreen == SessionScreen.None)
            {
                return;
            }

            _timer -= Time.unscaledDeltaTime;
            if (WantsToContinue())
            {
                _resultsRequested = true;
            }

            if (_timer > 0f && !_resultsRequested)
            {
                return;
            }

            CurrentScreen = SessionScreen.None;
            if (_service != null && _service.Current != null)
            {
                if (_service.Current.IsTutorial)
                {
                    _service.EndSession();
                }
                else
                {
                    _service.ShowResults();
                }
            }
        }

        private static bool WantsToContinue()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            {
                return true;
            }

            Touchscreen touch = Touchscreen.current;
            return touch != null && touch.primaryTouch.press.wasPressedThisFrame;
        }

        /// <summary>The screen as text, for the console until the real screens exist. Allocates (once per screen).</summary>
        public static string Describe(SessionScreen screen, RaceSession session, RaceResults results)
        {
            var text = new StringBuilder();
            switch (screen)
            {
                case SessionScreen.EndlessResults:
                    RacerResult you = results.PlayerResult;
                    text.Append("Endless run over: ").Append(you.DistanceTravelled.ToString("0")).Append("m, score ")
                        .Append(you.Stats.Score).Append(", ").Append(you.Stats.Coins).Append(" coins, best combo x")
                        .Append(Mathf.Max(1, you.Stats.BestCombo)).Append(", time ").Append(results.RaceDurationSeconds.ToString("0")).Append('s');
                    break;

                case SessionScreen.RoundResults:
                    text.Append(session.Mode == GameModeType.Cup
                        ? "Round " + (session.RoundIndex + 1) + "/" + session.RoundCount + " results - " + results.TrackName
                        : "Race results - " + results.TrackName);
                    for (int i = 0; i < results.Placings.Count; i++)
                    {
                        RacerResult r = results.Placings[i];
                        text.Append("\n  ").Append(r.Position).Append(". ").Append(r.DisplayName).Append("  +").Append(r.RoundPoints)
                            .Append(" pts  (score ").Append(r.Stats.Score).Append(')');
                    }

                    if (session.Mode == GameModeType.Cup)
                    {
                        AppendStandings(text, session);
                    }

                    break;

                case SessionScreen.CupPodium:
                    text.Append("Cup complete - ").Append(session.Cup != null ? session.Cup.DisplayName : "?");
                    AppendStandings(text, session);
                    text.Append("\n  Your trophy: ").Append(session.PlayerTrophy).Append("! Rewards: +").Append(session.RewardCoins).Append(" Paw Coins.");
                    break;
            }

            return text.ToString();
        }

        private static void AppendStandings(StringBuilder text, RaceSession session)
        {
            text.Append("\n  Standings:");
            IReadOnlyList<CupEntry> ranked = session.Standings.Ranked;
            for (int i = 0; i < ranked.Count; i++)
            {
                CupEntry e = ranked[i];
                text.Append("\n    ").Append(i + 1).Append(". ").Append(e.DisplayName).Append("  ").Append(e.Points).Append(" pts");
                if (session.Cup != null && session.IsComplete)
                {
                    text.Append("  ").Append(session.Cup.TrophyFor(i + 1));
                }
            }
        }
    }
}
