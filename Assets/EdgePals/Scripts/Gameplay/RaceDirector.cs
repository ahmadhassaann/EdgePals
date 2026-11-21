using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>The outcome of one completed race.</summary>
    public readonly struct RaceResult
    {
        public readonly float TimeSeconds;
        public readonly float DistanceMetres;
        public readonly int PawCoins;
        public readonly int Stars;
        public readonly int ObstacleHits;
        public readonly int CheckpointsPassed;

        public RaceResult(
            float timeSeconds, float distanceMetres, int pawCoins, int stars,
            int obstacleHits, int checkpointsPassed)
        {
            TimeSeconds = timeSeconds;
            DistanceMetres = distanceMetres;
            PawCoins = pawCoins;
            Stars = stars;
            ObstacleHits = obstacleHits;
            CheckpointsPassed = checkpointsPassed;
        }
    }

    /// <summary>
    /// Owns one race: builds and validates the track, streams it past the racer, tracks
    /// distance and time, and collects the result.
    ///
    /// Everything else in the race reports to this one place, so the UI, the audio system
    /// and later the Edge Computing layer each have a single thing to subscribe to rather
    /// than hunting for obstacles and collectibles individually.
    ///
    /// The racer is referenced through <see cref="IRacer"/>, so Module 2's real pet
    /// controller replaces the placeholder without touching this class.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class RaceDirector : MonoBehaviour
    {
        [Header("Track data")]
        [Tooltip("Lane layout, speeds and fairness rules.")]
        [SerializeField]
        private TrackConfig trackConfig;

        [Tooltip("Which race to build.")]
        [SerializeField]
        private TrackDefinition trackDefinition;

        [Tooltip("Pool of segments the track is assembled from.")]
        [SerializeField]
        private TrackSegmentLibrary segmentLibrary;

        [Header("Scene references")]
        [SerializeField]
        private TrackStreamer streamer;

        [Tooltip("Object implementing IRacer. The placeholder racer today, the real pet " +
                 "controller once Module 2 lands.")]
        [SerializeField]
        private MonoBehaviour racerBehaviour;

        [Tooltip("Prefab used for checkpoint banners. A bare trigger is generated if empty.")]
        [SerializeField]
        private GameObject checkpointPrefab;

        [Tooltip("Prefab used for the finish line. A bare trigger is generated if empty.")]
        [SerializeField]
        private GameObject finishLinePrefab;

        [Header("Feedback")]
        [Tooltip("Audio source used for collectible and stumble sounds.")]
        [SerializeField]
        private AudioSource feedbackAudioSource;

        [Tooltip("Pool used for pickup VFX. Normally the same pool the streamer uses. " +
                 "Leave empty and VFX fall back to Instantiate/Destroy, which is fine in " +
                 "the editor but costs frames on a low-end phone.")]
        [SerializeField]
        private PrefabPool feedbackPool;

        [Tooltip("Seconds a pickup VFX stays alive before returning to the pool. Must be at " +
                 "least as long as the effect itself, or it will be cut short.")]
        [SerializeField]
        [Range(0.2f, 4f)]
        private float collectVfxLifetime = 1.2f;

        [Header("Validation")]
        [Tooltip("Validate the assembled track at startup and log the report. Leave on: it is " +
                 "the safety net that stops an impossible track reaching a player.")]
        [SerializeField]
        private bool validateOnStart = true;

        [Header("Power-ups (P05)")]
        [Tooltip("Power-ups, signature moves and bubble placement rules. Leave empty for a race without power-ups.")]
        [SerializeField]
        private EdgePals.PowerUps.PowerUpCatalog powerUpCatalog;

        [Tooltip("The pooled power-up bubble prefab.")]
        [SerializeField]
        private GameObject powerUpBubblePrefab;

        [Header("Progression pickups (P12)")]
        [Tooltip("The pooled golden paw prefab (album stickers). Leave empty for none.")]
        [SerializeField]
        private GameObject goldenPawPrefab;

        [Tooltip("The pooled P-A-W-S letter prefab (weekly letter hunt). Leave empty for none.")]
        [SerializeField]
        private GameObject letterPrefab;

        [Tooltip("Golden paws planned per track (a session sets this through ConfigureSpecials; without a session there are none).")]
        [SerializeField]
        [Range(0, 2)]
        private int goldenPawsPerTrack = 2;

        [Tooltip("Refuse to start a race whose track has validation errors.")]
        [SerializeField]
        private bool abortOnValidationError = true;

        /// <summary>One pickup VFX in flight, with the moment it goes back to the pool.</summary>
        private struct ActiveVfx
        {
            public GameObject Instance;
            public float ReleaseTime;
        }

        private IRacer _racer;
        private TrackPlan _plan;
        private readonly List<EdgePals.PowerUps.PlannedPowerUp> _plannedPowerUps = new List<EdgePals.PowerUps.PlannedPowerUp>(16);
        private readonly List<ValidationIssue> _powerUpIssues = new List<ValidationIssue>(8);
        private readonly List<PlannedSpecial> _plannedSpecials = new List<PlannedSpecial>(4);
        private int _skipPawMask;
        private int _letter = -1;
        private bool _specialsConfigured;
        private readonly List<ValidationIssue> _validationIssues = new List<ValidationIssue>(32);
        private readonly List<GameObject> _markers = new List<GameObject>(8);
        private readonly List<Checkpoint> _checkpoints = new List<Checkpoint>(8);
        private readonly List<IRacer> _racers = new List<IRacer>(4);
        private readonly List<ActiveVfx> _activeVfx = new List<ActiveVfx>(16);
        private FinishLine _finishLine;

        private int _checkpointsPassed;
        private int _obstacleHits;
        private bool _externallyDriven;
        private float _streamFront;
        private float _streamRear;

        public bool IsRacing { get; private set; }

        public bool IsFinished { get; private set; }

        /// <summary>Seconds since the race started.</summary>
        public float ElapsedSeconds { get; private set; }

        /// <summary>Metres travelled from the start line.</summary>
        public float DistanceTravelled { get; private set; }

        /// <summary>Distance to the finish line, in metres.</summary>
        public float FinishDistance => _plan != null ? _plan.FinishDistance : 0f;

        /// <summary>Race completion from 0 to 1, for the progress bar and the speed curve.</summary>
        public float NormalisedProgress =>
            FinishDistance > 0f ? Mathf.Clamp01(DistanceTravelled / FinishDistance) : 0f;

        public int PawCoins { get; private set; }

        public int Stars { get; private set; }

        public TrackConfig Config => trackConfig;

        /// <summary>Which race this is. Read by the results table for the track id and name.</summary>
        public TrackDefinition TrackDefinition => trackDefinition;

        public event Action RaceStarted;
        public event Action<int, float> CheckpointPassed;
        public event Action<CollectibleDefinition, Vector3> CollectibleCollected;

        /// <summary>Raised with the kind hit and the racer that hit it.</summary>
        public event Action<ObstacleKind, IRacer> ObstacleHit;

        /// <summary>
        /// Raised when a racer crosses the line, with how far past it they already were.
        /// The race manager turns that overshoot into a sub-frame finish time, which is what
        /// makes a photo finish between two pets resolve correctly instead of by frame order.
        /// </summary>
        public event Action<IRacer, float> RacerReachedFinish;

        public event Action<RaceResult> RaceFinished;

        /// <summary>
        /// Raised whenever a racer is awarded coins (pickups, after Double Coins; Happy Bark's
        /// burst), with the amount actually awarded.
        /// </summary>
        public event Action<IRacer, int> CoinsAwarded;

        /// <summary>
        /// The track's own speed at this point in the race, before any per-racer adjustment.
        ///
        /// Stumbles, AI skill and the countdown freeze are all per-racer, so each racer's
        /// RaceParticipant applies them as a multiplier on top of this. With four pets on the
        /// track a single shared speed would mean one pet's mistake slowing all of them.
        /// </summary>
        public float BaseSpeed
        {
            get
            {
                if (trackConfig == null || !IsRacing)
                {
                    return 0f;
                }

                // P08 Endless: base speed ramping +1% (by default) every 20 s, up to the validated top speed.
                if (trackDefinition != null && trackDefinition.IsEndless)
                {
                    int steps = Mathf.FloorToInt(ElapsedSeconds / Mathf.Max(1f, trackDefinition.EndlessRampEverySeconds));
                    float ramped = trackConfig.BaseForwardSpeed * (1f + steps * trackDefinition.EndlessRampPercent * 0.01f);
                    return Mathf.Min(ramped, trackConfig.MaxForwardSpeed);
                }

                return trackConfig.GetSpeedAtProgress(NormalisedProgress);
            }
        }

        /// <summary>Stars on the whole track (for the all-stars bonus). Known once the track is prepared.</summary>
        public int TotalStars { get; private set; }

        private int _seedOverride;
        private bool _hasSeedOverride;

        /// <summary>
        /// P08: a per-run seed (Endless). Must be called before the track is prepared. Fixed-seed
        /// tracks ignore it unless they are Endless.
        /// </summary>
        public void SetSeedOverride(int seed)
        {
            _seedOverride = seed;
            _hasSeedOverride = true;
        }

        /// <summary>Kept for the single-racer stand-in; the same number as <see cref="BaseSpeed"/>.</summary>
        public float CurrentSpeed => BaseSpeed;

        /// <summary>Power-up bubbles on this track, in distance order. Empty without a catalog.</summary>
        public IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> PlannedPowerUps => _plannedPowerUps;

        public GameObject PowerUpBubblePrefab => powerUpBubblePrefab;

        /// <summary>Golden paws and the hunt letter on this track (P12), in distance order.</summary>
        public IReadOnlyList<PlannedSpecial> PlannedSpecials => _plannedSpecials;

        public GameObject GoldenPawPrefab => goldenPawPrefab;

        public GameObject LetterPrefab => letterPrefab;

        /// <summary>
        /// P12, before the race is prepared: how many golden paws the track has, which ones the
        /// child already found (bit per paw: not spawned), and the letter to hide (-1 for none).
        /// </summary>
        public void ConfigureSpecials(int pawCount, int skipPawMask, int letter)
        {
            goldenPawsPerTrack = Mathf.Clamp(pawCount, 0, 2);
            _skipPawMask = skipPawMask;
            _letter = letter;
            _specialsConfigured = true;
        }

        /// <summary>True if this planned pickup should appear (found paws stay hidden).</summary>
        public bool ShouldSpawn(PlannedSpecial special)
        {
            return special.Kind == SpecialPickupKind.Letter ? letterPrefab != null
                : goldenPawPrefab != null && (_skipPawMask & (1 << special.Index)) == 0;
        }

        public EdgePals.PowerUps.PowerUpCatalog PowerUpCatalog => powerUpCatalog;

        /// <summary>The planned track, available once the race has been prepared.</summary>
        public TrackPlan Plan => _plan;

        /// <summary>Every racer on the track, player first. Registered by the race manager.</summary>
        public IReadOnlyList<IRacer> Racers => _racers;

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private void OnDestroy()
        {
            if (ServiceLocator.TryGet(out RaceDirector registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<RaceDirector>();
            }

            RaceStarted = null;
            CheckpointPassed = null;
            CollectibleCollected = null;
            ObstacleHit = null;
            RacerReachedFinish = null;
            RaceFinished = null;
        }

        private void Start()
        {
            // A RaceManager, if there is one, runs the countdown and decides when to start.
            // Without one the director is self-driving, which is how the Module 3 track scene
            // and the standalone test scenes keep working unchanged.
            if (_externallyDriven)
            {
                return;
            }

            if (PrepareTrack())
            {
                BeginRace();
            }
        }

        private static int CountStars(TrackPlan plan)
        {
            int stars = 0;
            for (int i = 0; i < plan.Segments.Count; i++)
            {
                TrackSegmentAuthoring authoring = plan.Segments[i].Authoring;
                if (authoring == null)
                {
                    continue;
                }

                IReadOnlyList<CollectiblePlacement> placements = authoring.Collectibles;
                for (int c = 0; c < placements.Count; c++)
                {
                    if (placements[c].IsValid)
                    {
                        stars += placements[c].definition.StarValue * placements[c].SafeCount;
                    }
                }
            }

            return stars;
        }

        /// <summary>
        /// Chooses which racer is the player's (P10 pet bench). Must be called before Start.
        /// </summary>
        public void SetPlayerRacer(MonoBehaviour racer)
        {
            racerBehaviour = racer;
        }

        /// <summary>
        /// Chooses the track to race (P07; menus in P08). Must be called before the track is
        /// prepared, e.g. from a sceneLoaded callback - after that it is ignored.
        /// </summary>
        public void SetTrack(TrackDefinition track)
        {
            if (_plan != null)
            {
                GameLog.Warning("RaceDirector.SetTrack was called after the track was prepared. Ignored.", this);
                return;
            }

            if (track != null)
            {
                trackDefinition = track;
            }
        }

        /// <summary>
        /// Called by the race manager before Start, so the director waits to be told when to
        /// begin rather than starting a race the countdown has not finished yet.
        /// </summary>
        public void SetExternallyDriven()
        {
            _externallyDriven = true;
        }

        /// <summary>
        /// Adds a racer the track should test for checkpoints and the finish line.
        /// The player is registered automatically; the manager adds the AI competitors.
        /// </summary>
        public void RegisterRacer(IRacer racer)
        {
            if (racer == null || _racers.Contains(racer))
            {
                return;
            }

            _racers.Add(racer);
        }

        /// <summary>Sets the distance bounds the streamer keeps track alive between.</summary>
        public void SetStreamingWindow(float frontDistance, float rearDistance)
        {
            _streamFront = frontDistance;
            _streamRear = rearDistance;
        }

        /// <summary>
        /// Builds, validates and instantiates the track, without starting the clock.
        /// Returns false when the race must not run.
        /// </summary>
        public bool PrepareTrack()
        {
            if (!ResolveDependencies())
            {
                return false;
            }

            RegisterRacer(_racer);

            _plan = trackDefinition.IsEndless
                ? EdgePals.Endless.EndlessTrackGenerator.Build(trackDefinition, trackConfig,
                    _hasSeedOverride ? _seedOverride : trackDefinition.RandomSeed)
                : TrackPlan.Build(trackDefinition, segmentLibrary);
            TotalStars = CountStars(_plan);
            if (_plan.Segments.Count == 0)
            {
                GameLog.Error("Track plan is empty. Check the track definition and segment library.", this);
                return false;
            }

            if (validateOnStart && !ValidateTrack())
            {
                return false;
            }

            // The AI competitors read these, so they are built whether or not the designer
            // has validation switched on.
            _plan.BuildRows(trackConfig);

            // P05: power-up bubbles, planned from the same seed, then checked like the track.
            _plannedPowerUps.Clear();
            if (powerUpCatalog != null && powerUpBubblePrefab != null)
            {
                EdgePals.PowerUps.PowerUpPlanner.Build(_plan, trackConfig, trackDefinition, powerUpCatalog, _plannedPowerUps);
                _powerUpIssues.Clear();
                TrackValidator.ValidatePowerUps(_plan.Rows, _plannedPowerUps, trackConfig, _powerUpIssues);
                if (!TrackValidator.HasNoErrors(_powerUpIssues))
                {
                    for (int i = 0; i < _powerUpIssues.Count; i++)
                    {
                        GameLog.Error(_powerUpIssues[i].ToString(), this);
                    }

                    if (abortOnValidationError)
                    {
                        return false;
                    }
                }
            }

            PlanSpecials();
            streamer.Initialise(trackConfig, _plan, this);
            PlaceCheckpointsAndFinish();
            return true;
        }

        private void LateUpdate()
        {
            // Runs even after the finish, so effects still in flight are not stranded.
            if (_activeVfx.Count > 0)
            {
                ReleaseFinishedVfx();
            }

            if (!IsRacing)
            {
                return;
            }

            ElapsedSeconds += Time.deltaTime;
            DistanceTravelled = _racer.DistanceTravelled;

            UpdateDistanceTriggers();

            // Streamed after the racers have moved, so the window is never a frame behind.
            // The manager sets the bounds each frame; without one they are the player's.
            streamer.UpdateStreaming(
                Mathf.Max(_streamFront, DistanceTravelled),
                _externallyDriven ? _streamRear : DistanceTravelled);
        }

        // -----------------------------------------------------------------
        // Reports from track objects
        // -----------------------------------------------------------------

        /// <summary>
        /// Called by <see cref="Collectible"/> when the player picks something up.
        /// Only ever the player: the collectible itself refuses rivals.
        /// </summary>
        public void ReportCollected(CollectibleDefinition definition, Vector3 position, IRacer racer)
        {
            if (definition == null || racer == null || !racer.IsPlayerControlled)
            {
                return;
            }

            var powers = racer.Transform.GetComponent<EdgePals.PowerUps.PowerUpController>();
            float multiplier = powers != null ? powers.State.CoinMultiplier : 1f;
            int coins = Mathf.RoundToInt(definition.CoinValue * multiplier);

            PawCoins += coins;
            Stars += definition.StarValue;
            if (coins > 0)
            {
                CoinsAwarded?.Invoke(racer, coins);
            }

            PlayFeedback(definition.CollectSfx);

            SpawnCollectVfx(definition.CollectVfxPrefab, position);

            CollectibleCollected?.Invoke(definition, position);
        }

        /// <summary>Coins granted outside pickups (Happy Bark). Only the player's count towards the race total.</summary>
        public void AwardBonusCoins(IRacer racer, int coins)
        {
            if (racer == null || coins <= 0)
            {
                return;
            }

            if (racer.IsPlayerControlled)
            {
                PawCoins += coins;
            }

            CoinsAwarded?.Invoke(racer, coins);
        }

        /// <summary>
        /// Called by <see cref="Obstacle"/> when a racer fails to avoid it.
        ///
        /// The speed penalty is not applied here any more. Each racer's RaceParticipant owns
        /// its own stumble, because with four pets on the track a shared penalty would mean a
        /// rival tripping over a crate slowed the child down too.
        /// </summary>
        public void ReportObstacleHit(ObstacleKind kind, IRacer racer)
        {
            if (racer != null && racer.IsPlayerControlled)
            {
                _obstacleHits++;
            }

            GameLog.Info(
                (racer != null ? racer.DisplayName : "A racer") + " stumbled on " + kind + " at " +
                (racer != null ? racer.DistanceTravelled : DistanceTravelled).ToString("0.0") + "m.");

            ObstacleHit?.Invoke(kind, racer);
        }

        /// <summary>Called by <see cref="Checkpoint"/>.</summary>
        public void ReportCheckpointPassed(int index, float distance)
        {
            _checkpointsPassed++;
            GameLog.Info("Checkpoint " + index + " at " + distance.ToString("0.0") + "m, t=" +
                         ElapsedSeconds.ToString("0.00") + "s.");
            CheckpointPassed?.Invoke(index, ElapsedSeconds);
        }

        /// <summary>
        /// Called by <see cref="FinishLine"/> when a racer crosses, at most once per racer.
        ///
        /// When a race manager is driving, the director only forwards the crossing and lets
        /// the manager decide when the race as a whole is over - the child finishing third
        /// does not end the race, and the first pet home does not end it either.
        /// </summary>
        public void ReportFinishReached(IRacer racer, float overshootMetres)
        {
            RacerReachedFinish?.Invoke(racer, overshootMetres);

            if (_externallyDriven)
            {
                return;
            }

            // Standalone: the one racer crossing the line is the whole race.
            if (IsFinished)
            {
                return;
            }

            IsFinished = true;
            IsRacing = false;

            var result = new RaceResult(
                ElapsedSeconds, DistanceTravelled, PawCoins, Stars, _obstacleHits, _checkpointsPassed);

            GameLog.Info(
                "Race finished in " + result.TimeSeconds.ToString("0.00") + "s, " +
                result.PawCoins + " paw coins, " + result.Stars + " stars, " +
                result.ObstacleHits + " stumbles.");

            if (ServiceLocator.TryGet(out IGameStateService gameState))
            {
                gameState.ChangeState(GameState.Results);
            }

            RaceFinished?.Invoke(result);
        }

        // -----------------------------------------------------------------
        // Setup
        // -----------------------------------------------------------------

        private bool ResolveDependencies()
        {
            bool ok = true;

            if (trackConfig == null)
            {
                GameLog.Error("RaceDirector has no TrackConfig assigned.", this);
                ok = false;
            }

            if (trackDefinition == null)
            {
                GameLog.Error("RaceDirector has no TrackDefinition assigned.", this);
                ok = false;
            }

            // A multi-world track (P06) takes each leg's segments from its world.
            if (segmentLibrary == null && (trackDefinition == null || !trackDefinition.HasLegs))
            {
                GameLog.Error("RaceDirector has no TrackSegmentLibrary assigned.", this);
                ok = false;
            }

            if (streamer == null)
            {
                GameLog.Error("RaceDirector has no TrackStreamer assigned.", this);
                ok = false;
            }

            _racer = racerBehaviour as IRacer;
            if (_racer == null)
            {
                GameLog.Error(
                    "RaceDirector needs a racer that implements IRacer. " +
                    "Assign the placeholder racer, or Module 2's pet controller once it exists.",
                    this);
                ok = false;
            }

            return ok;
        }

        /// <summary>
        /// Runs the validator over the assembled track and logs a readable report.
        /// Returns false when the race must not start.
        /// </summary>
        /// <summary>
        /// P12: golden paws and the hunt letter, planned from the seed and checked like bubbles.
        /// A failed check only drops them (with an error in the log): they are a bonus, never
        /// a reason to cancel a race.
        /// </summary>
        private void PlanSpecials()
        {
            _plannedSpecials.Clear();

            // Only races that belong to a session have a profile to bank paws and letters into;
            // a scene played on its own (development, tests) races exactly as before P12.
            bool wanted = _specialsConfigured && (goldenPawPrefab != null && goldenPawsPerTrack > 0 || letterPrefab != null && _letter >= 0);
            if (!wanted || trackDefinition == null || trackDefinition.IsEndless)
            {
                return;
            }

            SpecialPickupPlanner.Build(_plan, trackConfig, trackDefinition, _plannedPowerUps,
                goldenPawPrefab != null ? goldenPawsPerTrack : 0, letterPrefab != null ? _letter : -1, _plannedSpecials);
            _powerUpIssues.Clear();
            TrackValidator.ValidateSpecialPickups(_plan.Rows, _plannedSpecials, _plannedPowerUps, trackConfig, _powerUpIssues);
            if (!TrackValidator.HasNoErrors(_powerUpIssues))
            {
                for (int i = 0; i < _powerUpIssues.Count; i++)
                {
                    GameLog.Error(_powerUpIssues[i].ToString(), this);
                }

                _plannedSpecials.Clear();
            }
        }

        private bool ValidateTrack()
        {
            _validationIssues.Clear();
            _plan.Validate(trackConfig, _validationIssues);

            if (_validationIssues.Count == 0)
            {
                GameLog.Info("Track '" + trackDefinition.DisplayName + "' validated: no issues.");
                return true;
            }

            int errors = 0;
            var report = new System.Text.StringBuilder();
            report.Append("[EdgePals] Track validation for '").Append(trackDefinition.DisplayName).AppendLine("'");

            for (int i = 0; i < _validationIssues.Count; i++)
            {
                ValidationIssue issue = _validationIssues[i];
                if (issue.Severity == ValidationSeverity.Error)
                {
                    errors++;
                }

                report.Append("  ").AppendLine(issue.ToString());
            }

            if (errors > 0)
            {
                GameLog.Error(report.ToString());
            }
            else
            {
                GameLog.Warning(report.ToString());
            }

            if (errors > 0 && abortOnValidationError)
            {
                GameLog.Error(
                    "Race aborted: the track has " + errors + " impossible or unfair section(s). " +
                    "Fix them, or untick 'Abort On Validation Error' to play anyway.");
                return false;
            }

            // Warnings and info never block a race; only errors do, and those returned above.
            return true;
        }

        /// <summary>
        /// Places the checkpoint banners and the finish line. These are few and permanent for
        /// the race, so they are plain instances rather than pooled objects.
        /// </summary>
        private void PlaceCheckpointsAndFinish()
        {
            for (int i = 0; i < _plan.CheckpointDistances.Count; i++)
            {
                float distance = _plan.CheckpointDistances[i];

                // Skip a checkpoint sitting on the start line; it would fire immediately.
                if (distance <= 1f)
                {
                    continue;
                }

                GameObject marker = CreateMarker(checkpointPrefab, "Checkpoint_" + i, distance);
                var checkpoint = marker.GetComponent<Checkpoint>();
                if (checkpoint == null)
                {
                    checkpoint = marker.AddComponent<Checkpoint>();
                }

                checkpoint.Configure(this, i, distance);
                _checkpoints.Add(checkpoint);
                _markers.Add(marker);
            }

            GameObject finishMarker = CreateMarker(finishLinePrefab, "FinishLine", _plan.FinishDistance);
            var finish = finishMarker.GetComponent<FinishLine>();
            if (finish == null)
            {
                finish = finishMarker.AddComponent<FinishLine>();
            }

            finish.Configure(this, _plan.FinishDistance);
            _finishLine = finish;
            _markers.Add(finishMarker);
        }

        /// <summary>
        /// Creates a trigger volume spanning the full track width. Falls back to a bare
        /// GameObject when no prefab is supplied, so the race still works without art.
        /// </summary>
        private GameObject CreateMarker(GameObject prefab, string markerName, float distance)
        {
            var position = new Vector3(0f, 0f, distance);

            GameObject marker = prefab != null
                ? Instantiate(prefab, position, Quaternion.identity, transform)
                : new GameObject(markerName);

            if (prefab == null)
            {
                marker.transform.SetParent(transform, false);
                marker.transform.position = position;
            }

            marker.name = markerName;

            var box = marker.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = marker.AddComponent<BoxCollider>();
            }

            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0f);
            box.size = new Vector3(trackConfig.LaneCount * trackConfig.LaneWidth + 2f, 3f, 0.5f);

            return marker;
        }

        /// <summary>
        /// Starts the clock and lets the racers move. Public so the race manager can call it
        /// the moment its countdown reaches GO.
        /// </summary>
        public void BeginRace()
        {
            ElapsedSeconds = 0f;
            DistanceTravelled = 0f;
            PawCoins = 0;
            Stars = 0;
            _obstacleHits = 0;
            _checkpointsPassed = 0;
            IsFinished = false;
            IsRacing = true;

            if (ServiceLocator.TryGet(out IGameStateService gameState))
            {
                gameState.ChangeState(GameState.Racing);
            }

            GameLog.Info(
                "Race '" + trackDefinition.DisplayName + "' started. Finish at " +
                _plan.FinishDistance.ToString("0") + "m across " + _plan.Segments.Count + " segments.");

            RaceStarted?.Invoke();
        }

        /// <summary>
        /// Stops the clock without declaring a winner. The race manager calls this once every
        /// racer is home, or once the grace period after the first finisher runs out.
        /// </summary>
        public void EndRace()
        {
            IsRacing = false;
            IsFinished = true;
        }

        /// <summary>
        /// Puts the track back to the state it was in before the countdown: markers armed,
        /// segments respawned from the start, counters cleared. Used by a race restart, so a
        /// retry does not need a scene reload.
        /// </summary>
        public void ResetForRestart()
        {
            IsRacing = false;
            IsFinished = false;
            ElapsedSeconds = 0f;
            DistanceTravelled = 0f;
            PawCoins = 0;
            Stars = 0;
            _obstacleHits = 0;
            _checkpointsPassed = 0;
            _streamFront = 0f;
            _streamRear = 0f;

            ReleaseAllVfx();

            // Markers are rearmed rather than rebuilt: the plan has not changed, so throwing
            // the instances away would only create garbage.
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                _checkpoints[i].Configure(this, _checkpoints[i].CheckpointIndex, _checkpoints[i].DistanceAlongTrack);
            }

            if (_finishLine != null)
            {
                _finishLine.Configure(this, _finishLine.DistanceAlongTrack);
            }

            if (streamer != null && _plan != null)
            {
                streamer.TeardownAll();
                streamer.Initialise(trackConfig, _plan, this);
            }
        }

        /// <summary>
        /// Backs the trigger volumes up with the racer's measured distance.
        ///
        /// Triggers are the normal path and fire first. But at top speed a 30 FPS frame
        /// covers 0.43m and a hitch covers more, so a thin volume can in principle be
        /// stepped over - and a missed finish line would leave the race running with no way
        /// for the player to end it. Each marker fires once, whichever path gets there first.
        /// </summary>
        private void UpdateDistanceTriggers()
        {
            for (int r = 0; r < _racers.Count; r++)
            {
                IRacer racer = _racers[r];
                if (racer == null)
                {
                    continue;
                }

                float distance = racer.DistanceTravelled;

                for (int i = 0; i < _checkpoints.Count; i++)
                {
                    _checkpoints[i].TryTriggerByDistance(racer, distance);
                }

                if (_finishLine != null)
                {
                    _finishLine.TryTriggerByDistance(racer, distance);
                }
            }
        }

        /// <summary>
        /// Spawns a pickup effect through the pool and schedules its return.
        ///
        /// A full race hands out well over a hundred coins, so Instantiate/Destroy per pickup
        /// is exactly the allocation churn that costs frames on a 4 GB Adreno device. The
        /// pool is optional: without one the effect still plays, just the expensive way.
        /// </summary>
        private void SpawnCollectVfx(GameObject prefab, Vector3 position)
        {
            if (prefab == null)
            {
                return;
            }

            if (feedbackPool == null)
            {
                GameObject fallback = Instantiate(prefab, position, Quaternion.identity);
                Destroy(fallback, collectVfxLifetime);
                return;
            }

            GameObject instance = feedbackPool.Get(prefab, position, Quaternion.identity);
            if (instance == null)
            {
                return;
            }

            _activeVfx.Add(new ActiveVfx
            {
                Instance = instance,
                ReleaseTime = Time.time + collectVfxLifetime
            });
        }

        /// <summary>Returns every pickup effect still in flight, whatever its timer says.</summary>
        private void ReleaseAllVfx()
        {
            for (int i = 0; i < _activeVfx.Count; i++)
            {
                if (feedbackPool != null)
                {
                    feedbackPool.Release(_activeVfx[i].Instance);
                }
            }

            _activeVfx.Clear();
        }

        /// <summary>Returns finished pickup effects to the pool. Allocates nothing.</summary>
        private void ReleaseFinishedVfx()
        {
            float now = Time.time;

            // Backwards so a removal cannot skip the next entry.
            for (int i = _activeVfx.Count - 1; i >= 0; i--)
            {
                if (_activeVfx[i].ReleaseTime > now)
                {
                    continue;
                }

                if (feedbackPool != null)
                {
                    feedbackPool.Release(_activeVfx[i].Instance);
                }

                _activeVfx.RemoveAt(i);
            }
        }

        /// <summary>
        /// Plays a one-shot through the shared source, at the player's chosen SFX volume when
        /// the settings service is available.
        /// </summary>
        private void PlayFeedback(AudioClip clip)
        {
            if (clip == null || feedbackAudioSource == null)
            {
                return;
            }

            float volume = 1f;
            if (ServiceLocator.TryGet(out ISettingsService settings))
            {
                volume = settings.SfxVolume;
            }

            if (volume > 0f)
            {
                feedbackAudioSource.PlayOneShot(clip, volume);
            }
        }
    }
}
