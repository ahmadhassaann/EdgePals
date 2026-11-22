using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Race
{
    /// <summary>
    /// Owns one four-pet race from the start line to the results.
    ///
    /// The split with <see cref="RaceDirector"/> is deliberate. The director owns the
    /// <em>track</em>: it builds and validates the plan, streams it, places the markers and
    /// supplies the shared pace. This owns the <em>race</em>: the countdown, the clock, who is
    /// in which place, who has finished, and what the results were. Module 3 keeps working on
    /// its own when there is no manager in the scene, which is what the RunnerTest and plain
    /// track scenes rely on.
    ///
    /// Everything a UI needs is an event on this class, so a HUD can be written later without
    /// either side knowing about the other.
    ///
    /// Runs before the director (execution order -200 against its -100) so it can take the
    /// wheel in Awake, before the director would otherwise start a race by itself.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-200)]
    public sealed class RaceManager : MonoBehaviour
    {
        [Header("Scene references")]
        [Tooltip("The track. Required.")]
        [SerializeField]
        private RaceDirector director;

        [Tooltip("Every racer in the field, player included. Order here is the tie-break " +
                 "order for a finish too close for even sub-frame timing to separate.")]
        [SerializeField]
        private List<RaceParticipant> participants = new List<RaceParticipant>(4);

        [Header("Countdown")]
        [Tooltip("Seconds on the start line before the countdown begins, so the scene has " +
                 "settled and the child can see the track before numbers appear.")]
        [SerializeField]
        [Range(0f, 3f)]
        private float waitingSeconds = 0.6f;

        [Tooltip("Counts down from this number. Three is the familiar one.")]
        [SerializeField]
        [Range(1, 5)]
        private int countdownFrom = 3;

        [Tooltip("Seconds per count. One second reads as a real countdown; faster feels rushed " +
                 "to a 7-year-old.")]
        [SerializeField]
        [Range(0.3f, 2f)]
        private float countdownStepSeconds = 1f;

        [Header("Finishing")]
        [Tooltip("Once the player is home, rivals still running get this long to finish before " +
                 "the race is called. Stops one stuck pet holding up the results screen.")]
        [SerializeField]
        [Range(1f, 30f)]
        private float graceSecondsAfterPlayer = 8f;

        [Tooltip("Absolute ceiling on a race, in seconds. The safety net for a player who " +
                 "stops playing entirely - the race ends rather than running forever.")]
        [SerializeField]
        [Range(60f, 600f)]
        private float maxRaceSeconds = 300f;

        [Tooltip("Seconds spent showing the finish before results are generated.")]
        [SerializeField]
        [Range(0f, 5f)]
        private float resultsDelaySeconds = 1.2f;

        [Header("Friendly catch-up")]
        [Tooltip("Gently ease the rivals off when the child is a long way behind, and nudge " +
                 "them along when the child is a long way ahead. It is bounded, it is applied " +
                 "ONLY to the AI, and it never touches the player - so the child's own pace, " +
                 "and their position, always mean exactly what they look like.")]
        [SerializeField]
        private bool friendlyCatchUp = true;

        [Tooltip("Metres of gap before any nudge starts. Inside this the rivals run at their " +
                 "profile pace and nothing is adjusted at all. A whole race only spreads the " +
                 "field by twenty-odd metres, so a deadzone of 35m or more never fires.")]
        [SerializeField]
        [Range(4f, 60f)]
        private float catchUpDeadzoneMetres = 10f;

        [Tooltip("Metres of gap at which the nudge reaches full strength.")]
        [SerializeField]
        [Range(20f, 150f)]
        private float catchUpFullEffectMetres = 45f;

        [Tooltip("Most the rivals are ever slowed when the child is behind. Keep it small: a " +
                 "large number turns a race into a scripted result.")]
        [SerializeField]
        [Range(0f, 0.20f)]
        private float maxRivalSlowdown = 0.07f;

        [Tooltip("Most the rivals are ever sped up when the child is far ahead, so a strong " +
                 "player still has someone in the mirror.")]
        [SerializeField]
        [Range(0f, 0.15f)]
        private float maxRivalSpeedUp = 0.04f;

        [Header("AI")]
        [Tooltip("Base seed for the rivals' small mistakes. Each racer gets a seed derived " +
                 "from this, so the same race plays out identically every time it is run - " +
                 "which is what lets a child learn a track, and what will make the Edge " +
                 "Computing experiments reproducible.")]
        [SerializeField]
        private int aiSeed = 4242;

        [Header("Debug")]
        [Tooltip("Log the countdown, each finish and the final table. Editor and development " +
                 "builds only.")]
        [SerializeField]
        private bool logRaceEvents = true;

        private readonly List<RaceParticipant> _standings = new List<RaceParticipant>(4);
        private readonly List<RaceParticipant> _previousOrder = new List<RaceParticipant>(4);
        private readonly List<RacerResult> _resultBuffer = new List<RacerResult>(4);

        private RaceState _state = RaceState.Waiting;
        private float _stateTimer;
        private int _countdownRemaining;
        private float _firstFinishTime = -1f;
        private float _playerFinishTime = -1f;
        private int _finishedCount;
        private bool _trackReady;
        private RaceParticipant _player;

        /// <summary>Where the race is in its lifecycle.</summary>
        public RaceState State => _state;

        /// <summary>
        /// P15: how generous the friendly catch-up is (1 = normal). The child's very first real
        /// race uses 2: rivals ahead ease off twice as much and the help starts at half the gap.
        /// Still only the rivals are touched, never the child's own pet.
        /// </summary>
        public float CatchUpBoost { get; set; } = 1f;

        /// <summary>Seconds since GO. Zero until the countdown finishes.</summary>
        public float ElapsedSeconds { get; private set; }

        /// <summary>The field, ordered by current place. Index 0 is the leader.</summary>
        public IReadOnlyList<RaceParticipant> Standings => _standings;

        /// <summary>Every racer, in registration order.</summary>
        public IReadOnlyList<RaceParticipant> Participants => participants;

        /// <summary>The player's participant, or null if the field has no player in it.</summary>
        public RaceParticipant Player => _player;

        /// <summary>The generated results, available from <see cref="RaceState.Results"/> onward.</summary>
        public RaceResults Results { get; private set; }

        /// <summary>Distance from the start line to the finish line, in metres.</summary>
        public float FinishDistance => director != null ? director.FinishDistance : 0f;

        /// <summary>
        /// P08 Endless: no finish line and no time limit; the run ends when <see cref="EndRaceNow"/>
        /// is called (the pet runs out of hearts). Set before Start.
        /// </summary>
        public bool IsEndless { get; private set; }

        public void SetEndless(bool endless)
        {
            IsEndless = endless;
        }

        // -----------------------------------------------------------------
        // P11 online races
        // -----------------------------------------------------------------

        private bool _startHeld;
        private IOnlineRaceAuthority _authority;
        private readonly List<OnlinePlacing> _onlinePlacings = new List<OnlinePlacing>(4);

        /// <summary>Holds the race on the start line until <see cref="ReleaseStart"/> (synchronised countdown).</summary>
        public void HoldStart()
        {
            _startHeld = true;
        }

        /// <summary>Starts the countdown now (all phones release at the same server time).</summary>
        public void ReleaseStart()
        {
            _startHeld = false;
            if (_state == RaceState.Waiting)
            {
                _stateTimer = waitingSeconds;
            }
        }

        /// <summary>
        /// Online: the room decides when the race is over and what the placings are (the host's
        /// official result), so every phone shows the same standings. Null offline.
        /// </summary>
        public void SetOnlineAuthority(IOnlineRaceAuthority authority)
        {
            _authority = authority;
        }

        public bool IsOnline => _authority != null;

        /// <summary>Ends a running race right now (Endless: out of hearts). Results follow as usual.</summary>
        public void EndRaceNow()
        {
            if (_state == RaceState.Racing)
            {
                CompleteRace();
            }
        }

        // -----------------------------------------------------------------
        // Events - everything a UI needs, and nothing it does not
        // -----------------------------------------------------------------

        /// <summary>Raised with (previous, current) whenever the lifecycle moves on.</summary>
        public event Action<RaceState, RaceState> StateChanged;

        /// <summary>Raised once per count with the number to show: 3, then 2, then 1.</summary>
        public event Action<int> CountdownTick;

        /// <summary>Raised the instant the pets are released. Show GO here.</summary>
        public event Action CountdownGo;

        /// <summary>Raised when a racer crosses the line, with the place they took.</summary>
        public event Action<RaceParticipant, int> RacerFinished;

        /// <summary>
        /// Raised whenever the running order actually changes, not every frame, so a HUD can
        /// animate a position swap without having to detect one itself.
        /// </summary>
        public event Action<IReadOnlyList<RaceParticipant>> StandingsChanged;

        /// <summary>Raised once, with the finished results table.</summary>
        public event Action<RaceResults> RaceCompleted;

        // -----------------------------------------------------------------
        // Lifecycle
        // -----------------------------------------------------------------

        private void Awake()
        {
            ServiceLocator.Register(this);

            // Before the director's own Start, so it does not begin a race the countdown has
            // not reached yet.
            if (director != null)
            {
                director.SetExternallyDriven();
            }
        }

        private void OnDestroy()
        {
            if (director != null)
            {
                director.RacerReachedFinish -= HandleRacerReachedFinish;
            }

            if (ServiceLocator.TryGet(out RaceManager registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<RaceManager>();
            }

            // Cleared so a scene reload cannot leave a listener holding a destroyed manager.
            StateChanged = null;
            CountdownTick = null;
            CountdownGo = null;
            RacerFinished = null;
            StandingsChanged = null;
            RaceCompleted = null;
        }

        private void Start()
        {
            if (director == null)
            {
                GameLog.Error("RaceManager has no RaceDirector assigned. No race can run.", this);
                enabled = false;
                return;
            }

            if (participants.Count == 0)
            {
                GameLog.Error("RaceManager has no participants. Assign the player and the rivals.", this);
                enabled = false;
                return;
            }

            _trackReady = director.PrepareTrack();
            if (!_trackReady)
            {
                // The director has already said why. Refusing to start is the right outcome:
                // it means the track failed validation.
                GameLog.Error("Race cannot start: the track was not prepared successfully.", this);
                enabled = false;
                return;
            }

            director.RacerReachedFinish += HandleRacerReachedFinish;

            InitialiseParticipants();
            EnterState(RaceState.Waiting);
        }

        private void Update()
        {
            if (!_trackReady)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            _stateTimer += deltaTime;

            switch (_state)
            {
                case RaceState.Waiting:
                    TickWaiting();
                    break;

                case RaceState.Countdown:
                    TickCountdown();
                    break;

                case RaceState.Racing:
                    TickRacing(deltaTime);
                    break;

                case RaceState.RaceComplete:
                    TickRaceComplete();
                    break;
            }
        }

        // -----------------------------------------------------------------
        // States
        // -----------------------------------------------------------------

        private void TickWaiting()
        {
            if (_startHeld || _stateTimer < waitingSeconds)
            {
                return;
            }

            EnterState(RaceState.Countdown);

            _countdownRemaining = countdownFrom;
            CountdownTick?.Invoke(_countdownRemaining);

            if (logRaceEvents)
            {
                GameLog.Info("Countdown: " + _countdownRemaining);
            }
        }

        private void TickCountdown()
        {
            if (_stateTimer < countdownStepSeconds)
            {
                return;
            }

            _stateTimer = 0f;
            _countdownRemaining--;

            if (_countdownRemaining > 0)
            {
                CountdownTick?.Invoke(_countdownRemaining);

                if (logRaceEvents)
                {
                    GameLog.Info("Countdown: " + _countdownRemaining);
                }

                return;
            }

            StartRacing();
        }

        private void StartRacing()
        {
            ElapsedSeconds = 0f;
            _firstFinishTime = -1f;
            _playerFinishTime = -1f;
            _finishedCount = 0;

            director.BeginRace();

            for (int i = 0; i < participants.Count; i++)
            {
                participants[i].Release();
            }

            EnterState(RaceState.Racing);
            CountdownGo?.Invoke();

            if (logRaceEvents)
            {
                GameLog.Info("GO - " + participants.Count + " racers, finish at " +
                             FinishDistance.ToString("0") + "m.");
            }
        }

        private void TickRacing(float deltaTime)
        {
            ElapsedSeconds += deltaTime;

            ApplyFriendlyCatchUp();

            for (int i = 0; i < participants.Count; i++)
            {
                participants[i].Tick(deltaTime);
            }

            UpdateStandings();
            UpdateStreamingWindow();

            // Online, the room ends the race for everyone at once (EndRaceNow).
            if (_authority == null && ShouldCompleteRace())
            {
                CompleteRace();
            }
        }

        private void TickRaceComplete()
        {
            if (_stateTimer < resultsDelaySeconds)
            {
                return;
            }

            // Online: wait for the host's official placings.
            if (_authority != null && !_authority.TryGetPlacings(_onlinePlacings))
            {
                return;
            }

            Results = GenerateResults();
            EnterState(RaceState.Results);

            if (ServiceLocator.TryGet(out IGameStateService gameState))
            {
                gameState.ChangeState(GameState.Results);
            }

            if (logRaceEvents)
            {
                GameLog.Info(Results.Describe());
            }

            RaceCompleted?.Invoke(Results);
        }

        private void EnterState(RaceState next)
        {
            RaceState previous = _state;
            _state = next;
            _stateTimer = 0f;

            if (previous != next)
            {
                StateChanged?.Invoke(previous, next);
            }
        }

        // -----------------------------------------------------------------
        // Finishing
        // -----------------------------------------------------------------

        /// <summary>
        /// One racer has crossed the line.
        ///
        /// The crossing is detected a frame late by definition - the pet is already some
        /// distance past the line when anything notices. <paramref name="overshootMetres"/> is
        /// exactly that distance, so dividing it by the pet's speed reconstructs the moment it
        /// actually crossed. Without that, two pets crossing on the same frame would be
        /// separated by the order their triggers happened to fire, which is not a race result.
        /// </summary>
        private void HandleRacerReachedFinish(IRacer racer, float overshootMetres)
        {
            if (_state != RaceState.Racing)
            {
                return;
            }

            RaceParticipant participant = FindParticipant(racer);
            if (participant == null || participant.HasFinished)
            {
                return;
            }

            float speed = participant.Runner != null ? participant.Runner.ForwardSpeed : 0f;
            float overshootSeconds = speed > 0.01f ? Mathf.Max(0f, overshootMetres) / speed : 0f;
            float finishTime = Mathf.Max(0f, ElapsedSeconds - overshootSeconds);

            if (!participant.MarkFinished(finishTime))
            {
                return;
            }

            _finishedCount++;

            if (_firstFinishTime < 0f)
            {
                _firstFinishTime = ElapsedSeconds;
            }

            if (participant.IsPlayer)
            {
                _playerFinishTime = ElapsedSeconds;
            }

            // Re-ranked before the event, so the place handed out is the real one.
            UpdateStandings();
            RacerFinished?.Invoke(participant, participant.Position);

            if (logRaceEvents)
            {
                GameLog.Info(participant.DisplayName + " finished " + participant.Position +
                             " in " + participant.FinishTime.ToString("0.000") + "s.");
            }
        }

        /// <summary>
        /// Three ways a race ends, in order of how much they should be relied on.
        ///
        /// Everyone home is the normal one. If the child is home and a rival is still out
        /// there, the grace period stops one pet holding up the results. And if the child has
        /// stopped playing altogether, the hard ceiling ends the race rather than leaving it
        /// running forever. Notice the child is never cut off by the grace period - a slow
        /// player always gets to cross their own finish line.
        /// </summary>
        private bool ShouldCompleteRace()
        {
            if (_finishedCount >= participants.Count)
            {
                return true;
            }

            if (_playerFinishTime >= 0f && ElapsedSeconds - _playerFinishTime > graceSecondsAfterPlayer)
            {
                return true;
            }

            // Endless runs end when the pet is out of hearts, never on the clock.
            return !IsEndless && ElapsedSeconds > maxRaceSeconds;
        }

        private void CompleteRace()
        {
            director.EndRace();

            for (int i = 0; i < participants.Count; i++)
            {
                // Anyone still running is stopped where they stand, and stays ranked on the
                // distance they covered.
                participants[i].AssistMultiplier = 1f;
                participants[i].Tick(0f);
            }

            UpdateStandings();
            EnterState(RaceState.RaceComplete);

            if (logRaceEvents)
            {
                GameLog.Info("Race complete after " + ElapsedSeconds.ToString("0.00") + "s (" +
                             _finishedCount + " of " + participants.Count + " finished).");
            }
        }

        private RaceResults GenerateResults()
        {
            _resultBuffer.Clear();
            if (_authority != null && _onlinePlacings.Count > 0)
            {
                return GenerateOnlineResults();
            }

            // P08: score, coins, stars, style counts and best combo from the scene's ScoreSystem.
            ServiceLocator.TryGet(out IRacerStatsProvider stats);

            for (int i = 0; i < _standings.Count; i++)
            {
                RaceParticipant participant = _standings[i];
                RacerStats racerStats = default;
                if (stats == null || !stats.TryGetStats(participant.RacerId, out racerStats))
                {
                    racerStats = default;
                }

                _resultBuffer.Add(new RacerResult(
                    participant.DisplayName,
                    participant.IsPlayer,
                    participant.Position,
                    participant.HasFinished,
                    participant.FinishTime,
                    participant.DistanceTravelled,
                    participant.ObstacleHits,
                    participant.RacerId,
                    racerStats,
                    0,
                    participant.PetId));
            }

            TrackDefinition track = director.TrackDefinition;

            return new RaceResults(
                track != null ? track.TrackId : "unknown",
                track != null ? track.DisplayName : "Race",
                ElapsedSeconds,
                director.PawCoins,
                director.Stars,
                new List<RacerResult>(_resultBuffer),
                director.TotalStars,
                IsEndless);
        }

        /// <summary>Results in the host's order, with each racer's reported stats (P11).</summary>
        private RaceResults GenerateOnlineResults()
        {
            _onlinePlacings.Sort((a, b) => a.Position.CompareTo(b.Position));
            for (int i = 0; i < _onlinePlacings.Count; i++)
            {
                OnlinePlacing placing = _onlinePlacings[i];
                RaceParticipant participant = placing.RacerId >= 0 && placing.RacerId < participants.Count ? participants[placing.RacerId] : null;
                if (participant == null)
                {
                    continue;
                }

                participant.Position = placing.Position;
                _resultBuffer.Add(new RacerResult(
                    participant.DisplayName,
                    participant.IsPlayer,
                    placing.Position,
                    placing.Finished,
                    placing.FinishTime,
                    placing.Distance,
                    placing.ObstacleHits,
                    participant.RacerId,
                    placing.Stats,
                    0,
                    participant.PetId));
            }

            TrackDefinition track = director.TrackDefinition;
            RacerResult player = default;
            for (int i = 0; i < _resultBuffer.Count; i++)
            {
                if (_resultBuffer[i].IsPlayer)
                {
                    player = _resultBuffer[i];
                }
            }

            return new RaceResults(
                track != null ? track.TrackId : "unknown",
                track != null ? track.DisplayName : "Race",
                ElapsedSeconds,
                player.Stats.Coins,
                player.Stats.Stars,
                new List<RacerResult>(_resultBuffer),
                director.TotalStars,
                IsEndless);
        }

        // -----------------------------------------------------------------
        // Standings and pacing
        // -----------------------------------------------------------------

        private void UpdateStandings()
        {
            RaceStandings.Rank(participants, _standings);

            // The event fires on a real change of order, not every frame, so a HUD is not
            // asked to re-sort four rows sixty times a second for nothing.
            bool changed = _standings.Count != _previousOrder.Count;

            if (!changed)
            {
                for (int i = 0; i < _standings.Count; i++)
                {
                    if (!ReferenceEquals(_standings[i], _previousOrder[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
            {
                return;
            }

            _previousOrder.Clear();
            _previousOrder.AddRange(_standings);
            StandingsChanged?.Invoke(_standings);
        }

        /// <summary>
        /// Keeps the field together, gently and only by moving the rivals.
        ///
        /// The player's own speed is never touched. That is the line between a kind race and a
        /// dishonest one: if the child is third, it is because the three pets in front covered
        /// more ground, and if they pull away it is because they are genuinely running better.
        /// What this does is stop a beginner being left alone on an empty track, and stop a
        /// strong player finishing with nobody in sight.
        /// </summary>
        private void ApplyFriendlyCatchUp()
        {
            if (!friendlyCatchUp || _player == null)
            {
                return;
            }

            float playerDistance = _player.DistanceTravelled;
            float boost = Mathf.Max(1f, CatchUpBoost);
            float deadzone = catchUpDeadzoneMetres / boost;
            float full = Mathf.Max(deadzone + 1f, catchUpFullEffectMetres / boost);
            float slowdown = Mathf.Min(0.3f, maxRivalSlowdown * boost);

            for (int i = 0; i < participants.Count; i++)
            {
                RaceParticipant rival = participants[i];
                if (rival.IsPlayer || rival.HasFinished)
                {
                    continue;
                }

                float gap = rival.DistanceTravelled - playerDistance;
                float strength = Mathf.InverseLerp(deadzone, full, Mathf.Abs(gap));

                if (strength <= 0f)
                {
                    rival.AssistMultiplier = 1f;
                    continue;
                }

                rival.AssistMultiplier = gap > 0f
                    ? 1f - slowdown * strength           // rival ahead: ease off
                    : 1f + maxRivalSpeedUp * strength;   // rival behind: close up
            }
        }

        /// <summary>
        /// Tells the streamer to keep track alive from the straggler to the leader.
        ///
        /// With one racer the window could follow that racer. With four it has to span the
        /// whole field, or a leading rival runs off the end of the built track and a trailing
        /// player has the ground recycled out from under them.
        /// </summary>
        private void UpdateStreamingWindow()
        {
            if (participants.Count == 0)
            {
                return;
            }

            float front = float.NegativeInfinity;
            float rear = float.PositiveInfinity;

            for (int i = 0; i < participants.Count; i++)
            {
                float distance = participants[i].DistanceTravelled;
                if (distance > front)
                {
                    front = distance;
                }

                if (distance < rear)
                {
                    rear = distance;
                }
            }

            director.SetStreamingWindow(front, rear);
        }

        // -----------------------------------------------------------------
        // Setup and restart
        // -----------------------------------------------------------------

        private void InitialiseParticipants()
        {
            _player = null;

            for (int i = participants.Count - 1; i >= 0; i--)
            {
                if (participants[i] == null)
                {
                    GameLog.Warning("RaceManager had an empty participant slot. Removed.", this);
                    participants.RemoveAt(i);
                }
            }

            IReadOnlyList<ObstacleRow> rows = director.Plan != null
                ? director.Plan.Rows
                : new List<ObstacleRow>();

            int trackSeed = director.TrackDefinition != null ? director.TrackDefinition.RandomSeed : 0;

            for (int i = 0; i < participants.Count; i++)
            {
                RaceParticipant participant = participants[i];
                participant.AssignRacerId(i);

                // Anything that is not the player drives itself through this seam. The manager
                // never names the AI: it asks the competitor how good it is and hands it the
                // validated rows to navigate.
                var competitor = participant.GetComponent<IRaceCompetitor>();

                if (competitor != null)
                {
                    // A seed per racer, derived from the track's seed, the AI seed and the
                    // racer's slot, so the whole field replays identically on the same track
                    // and differently on a different one.
                    competitor.Initialise(director.Config, rows, SeedUtility.Combine(trackSeed, aiSeed, i));

                    participant.Initialise(FinishDistance, competitor.SkillMultiplier);
                    participant.SetStumbleTuning(
                        competitor.StumbleSpeedMultiplier, competitor.StumbleRecoverySeconds);
                }
                else
                {
                    // The player's pace is the track's pace, exactly. No skill multiplier, no
                    // assist, no hidden hand on the throttle.
                    participant.Initialise(FinishDistance, 1f);
                }

                director.RegisterRacer(participant.Racer);

                if (participant.IsPlayer)
                {
                    if (_player != null)
                    {
                        GameLog.Warning(
                            "More than one racer is marked player-controlled. '" +
                            participant.DisplayName + "' will race as a rival for ranking purposes.",
                            this);
                    }
                    else
                    {
                        _player = participant;
                    }
                }
            }

            if (_player == null)
            {
                GameLog.Warning(
                    "No racer is marked player-controlled. The race will run, but there is " +
                    "nobody to collect pickups or to follow.", this);
            }

            UpdateStandings();
            UpdateStreamingWindow();
        }

        /// <summary>
        /// Runs the whole race again without reloading the scene.
        ///
        /// Everything that a race accumulates is rebuilt: the pets go back to the start line,
        /// the markers are rearmed, the streamed segments are recycled and respawned, and the
        /// clock and results are cleared. The track plan itself is not rebuilt, because it is
        /// deterministic - the same seed gives the same race, which is what makes a retry a
        /// fair second attempt rather than a different track.
        /// </summary>
        public void RestartRace()
        {
            if (!_trackReady)
            {
                return;
            }

            director.ResetForRestart();

            for (int i = 0; i < participants.Count; i++)
            {
                participants[i].ResetForRestart();
            }

            ElapsedSeconds = 0f;
            _firstFinishTime = -1f;
            _playerFinishTime = -1f;
            _finishedCount = 0;
            Results = null;

            // Cleared so the first ranking of the new race always reaches the HUD, even when
            // the field happens to come back in the order it finished in.
            _previousOrder.Clear();

            UpdateStandings();
            UpdateStreamingWindow();
            EnterState(RaceState.Waiting);

            if (logRaceEvents)
            {
                GameLog.Info("Race restarted.");
            }
        }

        private RaceParticipant FindParticipant(IRacer racer)
        {
            if (racer == null)
            {
                return null;
            }

            for (int i = 0; i < participants.Count; i++)
            {
                if (ReferenceEquals(participants[i].Racer, racer))
                {
                    return participants[i];
                }
            }

            return null;
        }

        /// <summary>Used by the scene builder to assemble the field from code.</summary>
        public void SetParticipants(List<RaceParticipant> field)
        {
            participants = field ?? new List<RaceParticipant>();
        }
    }
}
