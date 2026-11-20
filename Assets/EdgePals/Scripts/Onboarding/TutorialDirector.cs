using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Player;
using EdgePals.PowerUps;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Onboarding
{
    /// <summary>The move the ghost hand is showing.</summary>
    public enum TutorialGesture
    {
        None = 0,
        SwipeSideways = 1,
        SwipeLeft = 2,
        SwipeRight = 3,
        SwipeUp = 4,
        SwipeDown = 5,
        TapSignature = 6
    }

    /// <summary>
    /// P15 "Puppy School": coaches a first-time player through one short Meadow race with no
    /// rivals. It reads the obstacle rows ahead (the same rows the AI reads), and the first
    /// time each move is needed it slows the game to 30% and shows a ghost hand doing the
    /// swipe. When the obstacle is right in front of the pet the game almost stops, and it waits
    /// there until the child does the move. Lessons: change lane, jump, slide, coins, Zoomies,
    /// the signature move, finish.
    ///
    /// The child's commands are only held back while a lesson is showing (a wrong swipe would
    /// jump into an arch), and the time scale is never touched while the game is paused.
    /// Added at runtime by <see cref="RaceSessionBinder"/> for tutorial sessions only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialDirector : MonoBehaviour
    {
        [Tooltip("Game speed while a lesson is showing (the brief asks for 30%).")]
        [SerializeField]
        [Range(0.1f, 1f)]
        private float lessonTimeScale = 0.3f;

        [Tooltip("Game speed once the obstacle is right ahead and the child still has to act: nearly stopped, so it waits for them.")]
        [SerializeField]
        [Range(0.02f, 0.3f)]
        private float holdTimeScale = 0.06f;

        [Tooltip("How quickly the game speed changes, in time-scale units per real second.")]
        [SerializeField]
        [Range(0.5f, 10f)]
        private float timeScaleRate = 3f;

        [Tooltip("Seconds after GO before the first lesson (change lane).")]
        [SerializeField]
        [Range(0f, 5f)]
        private float firstLessonDelay = 1.2f;

        [Tooltip("Seconds an information caption (coins, Zoomies, finish) stays up.")]
        [SerializeField]
        [Range(1f, 6f)]
        private float captionSeconds = 3f;

        // How far ahead (seconds of running) a row starts its lesson. Lane changes need warning
        // early; jumps and slides are shown at their real timing.
        private const float LanePromptSeconds = 1.4f;
        private const float ActionPromptExtraSeconds = 0.6f;
        private const float JumpLeadFraction = 0.45f;
        private const float SlideLeadFraction = 0.4f;

        private RaceManager _manager;
        private RaceDirector _director;
        private RunnerController _runner;
        private PowerUpController _powers;
        private IReadOnlyList<ObstacleRow> _rows;
        private TrackConfig _config;
        private int _cursor;

        private bool _lessonLane;
        private bool _lessonJump;
        private bool _lessonSlide;
        private bool _coinsShown;
        private bool _zoomiesGiven;
        private bool _signatureDone;
        private bool _finishShown;
        private bool _ready;
        private bool _ended;

        // The lesson currently on screen.
        private TutorialGesture _gesture;
        private EvasionAction _rowAction;
        private int _rowIndex = -1;
        private int _wantedDirection;
        private bool _handVisible;
        private float _captionTimer;
        private float _scaleTarget = 1f;

        /// <summary>The gesture the ghost hand shows (None when no lesson is waiting).</summary>
        public TutorialGesture Gesture => _handVisible ? _gesture : TutorialGesture.None;

        /// <summary>Localisation key of the caption on screen, or null.</summary>
        public string CaptionKey { get; private set; }

        /// <summary>True while a lesson has slowed the game.</summary>
        public bool IsSlowed => _scaleTarget < 1f;

        /// <summary>Lessons finished so far (lane, jump, slide, coins, Zoomies, signature, finish).</summary>
        public int LessonsDone =>
            (_lessonLane ? 1 : 0) + (_lessonJump ? 1 : 0) + (_lessonSlide ? 1 : 0) + (_coinsShown ? 1 : 0) +
            (_zoomiesGiven ? 1 : 0) + (_signatureDone ? 1 : 0) + (_finishShown ? 1 : 0);

        public bool TaughtLane => _lessonLane;
        public bool TaughtJump => _lessonJump;
        public bool TaughtSlide => _lessonSlide;
        public bool TaughtSignature => _signatureDone;

        /// <summary>
        /// The command that completes the lesson on screen (for tests and the tap controls'
        /// highlight). Only meaningful while <see cref="Gesture"/> is not None.
        /// </summary>
        public RunnerCommand ExpectedCommand
        {
            get
            {
                switch (_gesture)
                {
                    case TutorialGesture.SwipeLeft: return RunnerCommand.MoveLeft;
                    case TutorialGesture.SwipeRight: return RunnerCommand.MoveRight;
                    case TutorialGesture.SwipeSideways: return _runner != null && _runner.CurrentLane == 0 ? RunnerCommand.MoveRight : RunnerCommand.MoveLeft;
                    case TutorialGesture.SwipeUp: return RunnerCommand.Jump;
                    case TutorialGesture.SwipeDown: return RunnerCommand.Slide;
                    default: return RunnerCommand.UseSignature;
                }
            }
        }

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private void OnDestroy()
        {
            if (ServiceLocator.TryGet(out TutorialDirector registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<TutorialDirector>();
            }

            Unhook();
            if (!RacePause.IsPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private void TryReady()
        {
            if (!ServiceLocator.TryGet(out _manager) || !ServiceLocator.TryGet(out _director) || _manager.Player == null ||
                _director.Plan == null)
            {
                return;
            }

            _runner = _manager.Player.Runner;
            if (_runner == null || _runner.Tuning == null)
            {
                return;
            }

            _powers = _manager.Player.GetComponent<PowerUpController>();
            _rows = _director.Plan.Rows;
            _config = _director.Config;
            _runner.CommandFilter = AllowCommand;
            _runner.CommandAccepted += HandleCommand;
            _manager.RacerFinished += HandleFinished;
            _ready = true;
            GameLog.Info("Puppy School: " + _rows.Count + " obstacle rows to learn on.");
        }

        private void Unhook()
        {
            if (_runner != null)
            {
                _runner.CommandFilter = null;
                _runner.CommandAccepted -= HandleCommand;
            }

            if (_manager != null)
            {
                _manager.RacerFinished -= HandleFinished;
            }
        }

        private void Update()
        {
            if (!_ready)
            {
                TryReady();
                return;
            }

            if (_ended || _manager.State != RaceState.Racing)
            {
                _scaleTarget = 1f;
                ApplyTimeScale();
                return;
            }

            if (_captionTimer > 0f)
            {
                _captionTimer -= Time.unscaledDeltaTime;
                if (_captionTimer <= 0f && _gesture == TutorialGesture.None)
                {
                    CaptionKey = null;
                }
            }

            float distance = _runner.DistanceTravelled;
            while (_cursor < _rows.Count && _rows[_cursor].Distance < distance - 1f)
            {
                if (_rowIndex == _cursor)
                {
                    // The row went by without the move (the child stumbled): try again on the next one.
                    ClearLesson();
                }

                _cursor++;
            }

            if (_gesture == TutorialGesture.None)
            {
                PickNextLesson(distance);
            }

            if (_gesture != TutorialGesture.None)
            {
                TickLesson(distance);
            }

            ApplyTimeScale();
        }

        // -----------------------------------------------------------------
        // Choosing lessons
        // -----------------------------------------------------------------

        private void PickNextLesson(float distance)
        {
            float speed = Mathf.Max(1f, _runner.ForwardSpeed);
            RunnerTuning tuning = _runner.Tuning;

            // An obstacle that needs a move not learnt yet comes first.
            if (_cursor < _rows.Count)
            {
                ObstacleRow row = _rows[_cursor];
                float secondsToRow = (row.Distance - distance) / speed;
                EvasionAction needed = NeededAction(row, _runner.CurrentLane, out int direction);
                if (needed == EvasionAction.ChangeLane && !_lessonLane && secondsToRow <= LanePromptSeconds)
                {
                    StartRowLesson(_cursor, needed, direction);
                    return;
                }

                // A jump or slide still to learn sits one lane over: guide the child into that
                // lane first ("this way!"), so every lesson comes up whatever lane they chose.
                int steer = SteerTowardsLesson(row, needed);
                if (steer != 0 && secondsToRow <= LanePromptSeconds + 0.5f)
                {
                    StartRowLesson(_cursor, EvasionAction.ChangeLane, steer);
                    CaptionKey = "tutorial.thisway";
                    return;
                }

                if (needed == EvasionAction.Jump && !_lessonJump && secondsToRow <= tuning.JumpDuration * JumpLeadFraction + ActionPromptExtraSeconds)
                {
                    StartRowLesson(_cursor, needed, 0);
                    return;
                }

                if (needed == EvasionAction.Slide && !_lessonSlide && secondsToRow <= tuning.SlideDuration * SlideLeadFraction + ActionPromptExtraSeconds)
                {
                    StartRowLesson(_cursor, needed, 0);
                    return;
                }
            }

            float progress = _director.FinishDistance > 0f ? distance / _director.FinishDistance : 0f;

            // Lesson 1: change lane, on open track, once the race is under way.
            if (!_lessonLane && _manager.ElapsedSeconds >= firstLessonDelay && NextRowSeconds(distance, speed) > 2.5f)
            {
                _gesture = TutorialGesture.SwipeSideways;
                _rowIndex = -1;
                _handVisible = true;
                _scaleTarget = lessonTimeScale;
                CaptionKey = "tutorial.lane";
                return;
            }

            if (!_lessonLane)
            {
                return;
            }

            if (!_coinsShown)
            {
                _coinsShown = true;
                ShowCaption("tutorial.coins");
                return;
            }

            if (_captionTimer > 0f)
            {
                return;
            }

            if (!_zoomiesGiven && (progress >= 0.45f || (_lessonJump && _lessonSlide)))
            {
                _zoomiesGiven = true;
                GrantZoomies();
                ShowCaption("tutorial.zoomies");
                return;
            }

            if (_zoomiesGiven && !_signatureDone && progress >= 0.62f && (_powers == null || _powers.State.Timed == null))
            {
                if (_powers == null || _powers.Signature == null)
                {
                    _signatureDone = true;
                    return;
                }

                int missing = _powers.State.ChargeCoins - _powers.State.ChargedCoins;
                if (missing > 0)
                {
                    _powers.AddCoins(missing);
                }

                _gesture = TutorialGesture.TapSignature;
                _rowIndex = -1;
                _handVisible = true;
                _scaleTarget = lessonTimeScale;
                CaptionKey = "tutorial.signature";
                return;
            }

            if (!_finishShown && progress >= 0.82f)
            {
                _finishShown = true;
                ShowCaption("tutorial.finish");
            }
        }

        private void StartRowLesson(int rowIndex, EvasionAction action, int direction)
        {
            _rowIndex = rowIndex;
            _rowAction = action;
            _wantedDirection = direction;
            _scaleTarget = lessonTimeScale;
            switch (action)
            {
                case EvasionAction.ChangeLane:
                    _gesture = direction < 0 ? TutorialGesture.SwipeLeft : direction > 0 ? TutorialGesture.SwipeRight : TutorialGesture.SwipeSideways;
                    CaptionKey = "tutorial.dodge";
                    break;
                case EvasionAction.Jump:
                    _gesture = TutorialGesture.SwipeUp;
                    CaptionKey = "tutorial.jump";
                    break;
                default:
                    _gesture = TutorialGesture.SwipeDown;
                    CaptionKey = "tutorial.slide";
                    break;
            }

            // Lane changes are shown at once; jumps and slides only at their real timing.
            _handVisible = action == EvasionAction.ChangeLane;
        }

        private void TickLesson(float distance)
        {
            if (_rowIndex < 0 || _rowIndex >= _rows.Count)
            {
                return;
            }

            float speed = Mathf.Max(1f, _runner.ForwardSpeed);
            float secondsToRow = (_rows[_rowIndex].Distance - distance) / speed;
            RunnerTuning tuning = _runner.Tuning;
            float moment = _rowAction == EvasionAction.Jump ? tuning.JumpDuration * JumpLeadFraction
                : _rowAction == EvasionAction.Slide ? tuning.SlideDuration * SlideLeadFraction
                : tuning.LaneChangeDuration + 0.35f;

            if (secondsToRow <= moment + 0.08f)
            {
                _handVisible = true;
                _scaleTarget = holdTimeScale;
            }
        }

        private void ShowCaption(string key)
        {
            CaptionKey = key;
            _captionTimer = captionSeconds;
        }

        private void ClearLesson()
        {
            _gesture = TutorialGesture.None;
            _rowIndex = -1;
            _handVisible = false;
            _scaleTarget = 1f;
            if (_captionTimer <= 0f)
            {
                CaptionKey = null;
            }
        }

        private float NextRowSeconds(float distance, float speed)
        {
            return _cursor < _rows.Count ? (_rows[_cursor].Distance - distance) / speed : float.MaxValue;
        }

        /// <summary>What the pet must do in its lane to pass the row; for a blocked lane, which way to go.</summary>
        private EvasionAction NeededAction(ObstacleRow row, int lane, out int direction)
        {
            direction = 0;
            if (lane < 0 || lane >= row.LaneActions.Length)
            {
                return EvasionAction.None;
            }

            if (row.IsLaneSafe(lane))
            {
                return row.GetAction(lane);
            }

            int best = int.MaxValue;
            for (int other = 0; other < row.LaneActions.Length; other++)
            {
                // Only a neighbour: one swipe is one lesson.
                if (Mathf.Abs(other - lane) == 1 && row.IsLaneSafe(other))
                {
                    int score = row.GetAction(other) == EvasionAction.None ? 0 : 1;
                    if (score < best)
                    {
                        best = score;
                        direction = other - lane;
                    }
                    else if (score == best)
                    {
                        direction = 0; // either side works
                    }
                }
            }

            return best == int.MaxValue ? EvasionAction.None : EvasionAction.ChangeLane;
        }

        /// <summary>
        /// -1 / +1 when a neighbouring lane of this row needs a jump or slide not learnt yet (and
        /// the child's own lane does not), otherwise 0.
        /// </summary>
        private int SteerTowardsLesson(ObstacleRow row, EvasionAction neededHere)
        {
            int lane = _runner.CurrentLane;
            for (int pass = 0; pass < 2; pass++)
            {
                EvasionAction wanted = pass == 0 ? EvasionAction.Jump : EvasionAction.Slide;
                bool learnt = pass == 0 ? _lessonJump : _lessonSlide;
                if (learnt || neededHere == wanted)
                {
                    continue;
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    int other = lane + side;
                    if (other >= 0 && other < row.LaneActions.Length && row.IsLaneSafe(other) && row.GetAction(other) == wanted)
                    {
                        return side;
                    }
                }
            }

            return 0;
        }

        private void GrantZoomies()
        {
            if (_powers == null || _powers.Catalog == null)
            {
                return;
            }

            IReadOnlyList<PowerUpDefinition> list = _powers.Catalog.PowerUps;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].PowerUpId == "zoomies")
                {
                    _powers.Collect(list[i]);
                    return;
                }
            }
        }

        // -----------------------------------------------------------------
        // The child's moves
        // -----------------------------------------------------------------

        /// <summary>While a lesson is showing only its move gets through; otherwise everything does.</summary>
        private bool AllowCommand(RunnerCommand command)
        {
            if (_gesture == TutorialGesture.None)
            {
                return true;
            }

            if (!Matches(command))
            {
                return false;
            }

            // Sideways towards the fence would only bump: not the lesson.
            if (_gesture == TutorialGesture.SwipeSideways && _config != null &&
                ((command == RunnerCommand.MoveLeft && _runner.CurrentLane <= 0) ||
                 (command == RunnerCommand.MoveRight && _runner.CurrentLane >= _config.LaneCount - 1)))
            {
                return false;
            }

            // A jump or slide swiped before the hand appears would be too early to clear the
            // obstacle; it is held back until the right moment.
            return _handVisible;
        }

        private bool Matches(RunnerCommand command)
        {
            switch (_gesture)
            {
                case TutorialGesture.SwipeSideways: return command == RunnerCommand.MoveLeft || command == RunnerCommand.MoveRight;
                case TutorialGesture.SwipeLeft: return command == RunnerCommand.MoveLeft;
                case TutorialGesture.SwipeRight: return command == RunnerCommand.MoveRight;
                case TutorialGesture.SwipeUp: return command == RunnerCommand.Jump;
                case TutorialGesture.SwipeDown: return command == RunnerCommand.Slide;
                case TutorialGesture.TapSignature: return command == RunnerCommand.UseSignature;
                default: return true;
            }
        }

        private void HandleCommand(RunnerCommand command)
        {
            if (_gesture == TutorialGesture.None || !Matches(command))
            {
                return;
            }

            switch (_gesture)
            {
                case TutorialGesture.SwipeSideways:
                case TutorialGesture.SwipeLeft:
                case TutorialGesture.SwipeRight:
                    _lessonLane = true;
                    break;
                case TutorialGesture.SwipeUp:
                    _lessonJump = true;
                    break;
                case TutorialGesture.SwipeDown:
                    _lessonSlide = true;
                    break;
                case TutorialGesture.TapSignature:
                    _signatureDone = true;
                    break;
            }

            ClearLesson();
            ShowCaption("tutorial.great");
        }

        private void HandleFinished(RaceParticipant participant, int place)
        {
            if (participant == null || !participant.IsPlayer)
            {
                return;
            }

            _ended = true;
            _finishShown = true;
            ClearLesson();
            CaptionKey = "tutorial.done";
            _captionTimer = 10f;
            EdgePals.Progression.ProfileService.Ensure().MarkTutorialDone();
        }

        /// <summary>The Skip button: Puppy School counts as done and the menu opens.</summary>
        public void Skip()
        {
            if (_ended)
            {
                return;
            }

            _ended = true;
            ClearLesson();
            if (!RacePause.IsPaused)
            {
                Time.timeScale = 1f;
            }

            EdgePals.Progression.ProfileService.Ensure().MarkTutorialDone();
            GameLog.Info("Puppy School skipped.");
            if (ServiceLocator.TryGet(out SessionService sessions) && sessions.Current != null)
            {
                sessions.EndSession();
            }
        }

        private void ApplyTimeScale()
        {
            if (RacePause.IsPaused)
            {
                return;
            }

            float next = Mathf.MoveTowards(Time.timeScale, _scaleTarget, timeScaleRate * Time.unscaledDeltaTime);
            if (!Mathf.Approximately(next, Time.timeScale))
            {
                Time.timeScale = next;
            }
        }
    }
}
