using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace EdgePals.Player
{
    /// <summary>
    /// Turns finger swipes into <see cref="RunnerCommand"/>s.
    ///
    /// Design notes, because a swipe recogniser is mostly its edge cases:
    ///
    /// - A swipe fires the moment it passes the distance threshold, not when the finger
    ///   lifts. Waiting for the lift adds the length of the gesture to the input latency,
    ///   which is exactly the thing that makes a runner feel unresponsive.
    /// - The threshold is a fraction of the screen, not a pixel count, so it means the same
    ///   physical flick on a 720p phone and on a tablet.
    /// - Each finger is tracked in its own slot and produces one command, so a second finger
    ///   landing mid-swipe cannot steal or duplicate the first one.
    /// - A cancelled touch (a system gesture, a notification, the app losing focus) is
    ///   dropped without ever producing a command.
    /// - A slow drag is not a swipe. Past Max Swipe Seconds the finger is ignored until it
    ///   lifts, so resting a thumb on the screen does not fire anything.
    /// - A diagonal is resolved by the dominant axis, and when neither axis clearly wins the
    ///   recogniser waits for more travel rather than guessing.
    ///
    /// The mouse is supported as well, so swipes can be tested in the Editor Game view by
    /// click-dragging, not only on a device.
    ///
    /// This component only recognises gestures. Whether the pet is allowed to jump right now
    /// is <see cref="RunnerController"/>'s decision, not this one's.
    /// </summary>
    /// <remarks>
    /// Runs before the controller (which sits at the default 0), so a command is always
    /// acted on in the same frame the player made it rather than the next one.
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class MobileSwipeInput : MonoBehaviour, IRunnerInput
    {
        /// <summary>Pointer id used for the mouse, kept out of the way of real touch ids.</summary>
        private const int MousePointerId = -1;

        [Header("Swipe recognition")]
        [Tooltip("How far a finger must travel to count as a swipe, as a fraction of the " +
                 "shorter screen edge. 0.045 is about 4mm on a 720p phone: short enough for a " +
                 "quick flick, long enough that a tap never registers as one.")]
        [SerializeField]
        [Range(0.01f, 0.2f)]
        private float minSwipeScreenFraction = 0.045f;

        [Tooltip("A gesture slower than this is treated as a drag and ignored until the finger " +
                 "lifts. Stops a resting thumb from firing commands.")]
        [SerializeField]
        [Range(0.1f, 2f)]
        private float maxSwipeSeconds = 0.6f;

        [Tooltip("How much one axis must beat the other to win a diagonal swipe. 1 accepts any " +
                 "diagonal immediately; higher values wait for the player to commit.")]
        [SerializeField]
        [Range(1f, 2.5f)]
        private float axisDominance = 1.2f;

        [Header("Extra gestures")]
        [Tooltip("Let one finger produce more than one command without lifting, so a child can " +
                 "keep dragging. Off by default: one deliberate gesture per finger is easier to " +
                 "predict, and a fast flick cannot turn into three lane changes.")]
        [SerializeField]
        private bool allowChainedSwipes;

        [Tooltip("Seconds before a chained swipe can fire again on the same finger.")]
        [SerializeField]
        [Range(0.05f, 0.5f)]
        private float chainedSwipeCooldown = 0.12f;

        [Tooltip("Treat a quick tap as a jump. Off by default because Module 2 specifies swipe " +
                 "up for jump; it is here because taps test well with younger players.")]
        [SerializeField]
        private bool tapToJump;

        [Tooltip("Longest press still counted as a tap, in seconds.")]
        [SerializeField]
        [Range(0.05f, 0.5f)]
        private float maxTapSeconds = 0.2f;

        [Header("Editor testing")]
        [Tooltip("Recognise a left-button click-drag in the Game view as a swipe. Harmless on " +
                 "a phone, which has no mouse.")]
        [SerializeField]
        private bool allowMouseSwipe = true;

        /// <summary>One entry per finger slot, plus a separate one for the mouse. Never resized per frame.</summary>
        private SwipeTrack[] _tracks = new SwipeTrack[10];

        private SwipeTrack _mouseTrack;
        private float _thresholdPixels;
        private int _cachedScreenWidth;
        private int _cachedScreenHeight;

        public event Action<RunnerCommand> CommandIssued;

        [Tooltip("Two taps within this many seconds fire the pet's signature move.")]
        [SerializeField]
        [Range(0.1f, 0.6f)]
        private float doubleTapSeconds = 0.3f;

        private float _lastTapTime = float.NegativeInfinity;

        private void OnEnable()
        {
            RefreshThreshold();
            ResetInput();
        }

        private void OnDisable()
        {
            ResetInput();
        }

        /// <summary>
        /// Android can take the screen away at any moment - a call, the task switcher, the
        /// notification shade. The finger that was mid-swipe never sends an Ended phase, so
        /// the half-finished gesture is dropped here instead of firing on the way back in.
        /// </summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ResetInput();
            }
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
            {
                ResetInput();
            }
        }

        public void ResetInput()
        {
            for (int i = 0; i < _tracks.Length; i++)
            {
                _tracks[i].Active = false;
            }

            _mouseTrack.Active = false;
        }

        private void Update()
        {
            RefreshThreshold();
            ReadTouches();

            if (allowMouseSwipe)
            {
                ReadMouse();
            }
        }

        // -----------------------------------------------------------------
        // Devices
        // -----------------------------------------------------------------

        private void ReadTouches()
        {
            Touchscreen screen = Touchscreen.current;
            if (screen == null)
            {
                return;
            }

            ReadOnlyArray<TouchControl> touches = screen.touches;
            EnsureCapacity(touches.Count);

            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl touch = touches[i];
                TouchPhase phase = touch.phase.ReadValue();

                if (phase == TouchPhase.None)
                {
                    _tracks[i].Active = false;
                    continue;
                }

                int pointerId = touch.touchId.ReadValue();
                Vector2 position = touch.position.ReadValue();

                switch (phase)
                {
                    case TouchPhase.Began:
                        Begin(ref _tracks[i], pointerId, position);
                        break;

                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        // A slot can be reused by a new finger without this component ever
                        // seeing the Began phase, so an unfamiliar id starts a fresh gesture
                        // rather than measuring from the previous finger's position.
                        if (!_tracks[i].Active || _tracks[i].PointerId != pointerId)
                        {
                            Begin(ref _tracks[i], pointerId, position);
                        }
                        else
                        {
                            Evaluate(ref _tracks[i], position);
                        }

                        break;

                    case TouchPhase.Ended:
                        if (_tracks[i].Active && _tracks[i].PointerId == pointerId)
                        {
                            Evaluate(ref _tracks[i], position);
                            TryTap(ref _tracks[i], position);
                        }

                        _tracks[i].Active = false;
                        break;

                    default:
                        // Canceled, and anything a future Input System version adds: no command.
                        _tracks[i].Active = false;
                        break;
                }
            }
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                _mouseTrack.Active = false;
                return;
            }

            Vector2 position = mouse.position.ReadValue();

            if (mouse.leftButton.wasPressedThisFrame)
            {
                Begin(ref _mouseTrack, MousePointerId, position);
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (_mouseTrack.Active)
                {
                    Evaluate(ref _mouseTrack, position);
                    TryTap(ref _mouseTrack, position);
                }

                _mouseTrack.Active = false;
            }
            else if (mouse.leftButton.isPressed)
            {
                if (_mouseTrack.Active)
                {
                    Evaluate(ref _mouseTrack, position);
                }
            }
            else
            {
                _mouseTrack.Active = false;
            }
        }

        // -----------------------------------------------------------------
        // Recognition
        // -----------------------------------------------------------------

        private void Begin(ref SwipeTrack track, int pointerId, Vector2 position)
        {
            track.Active = true;
            track.PointerId = pointerId;
            track.Start = position;

            // Unscaled: a paused or slow-motion game must still read finger speed correctly.
            track.StartTime = Time.unscaledTime;
            track.NextAllowedTime = 0f;

            // A finger that lands on a HUD button (pause, signature) belongs to that button:
            // it is tracked but never becomes a swipe or a tap.
            track.Consumed = TouchBlockers.IsBlocked(position);
        }

        private void Evaluate(ref SwipeTrack track, Vector2 position)
        {
            if (track.Consumed)
            {
                return;
            }

            float held = Time.unscaledTime - track.StartTime;
            if (held > maxSwipeSeconds)
            {
                // Too slow to be a flick. Ignore this finger until it lifts.
                track.Consumed = true;
                return;
            }

            if (Time.unscaledTime < track.NextAllowedTime)
            {
                return;
            }

            Vector2 delta = position - track.Start;
            float horizontal = Mathf.Abs(delta.x);
            float vertical = Mathf.Abs(delta.y);
            float travelled = Mathf.Max(horizontal, vertical);

            if (travelled < _thresholdPixels)
            {
                return;
            }

            bool horizontalWins = horizontal >= vertical * axisDominance;
            bool verticalWins = vertical >= horizontal * axisDominance;

            if (!horizontalWins && !verticalWins)
            {
                // A true diagonal. Give the player a chance to commit; if they keep going
                // without ever committing, take the larger axis rather than dropping the swipe.
                if (travelled < _thresholdPixels * 2f)
                {
                    return;
                }

                horizontalWins = horizontal >= vertical;
            }

            RunnerCommand command;
            if (horizontalWins)
            {
                command = delta.x > 0f ? RunnerCommand.MoveRight : RunnerCommand.MoveLeft;
            }
            else
            {
                command = delta.y > 0f ? RunnerCommand.Jump : RunnerCommand.Slide;
            }

            Emit(command);

            if (allowChainedSwipes)
            {
                // Re-anchor so the next gesture is measured from here, with a short cooldown
                // so one long flick cannot register as several commands in a row.
                track.Start = position;
                track.StartTime = Time.unscaledTime;
                track.NextAllowedTime = Time.unscaledTime + chainedSwipeCooldown;
            }
            else
            {
                track.Consumed = true;
            }
        }

        private void TryTap(ref SwipeTrack track, Vector2 position)
        {
            if (track.Consumed)
            {
                return;
            }

            if (Time.unscaledTime - track.StartTime > maxTapSeconds)
            {
                return;
            }

            Vector2 delta = position - track.Start;
            if (Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) >= _thresholdPixels)
            {
                return;
            }

            track.Consumed = true;

            // A quick second tap anywhere fires the signature move (P05).
            if (Time.unscaledTime - _lastTapTime <= doubleTapSeconds)
            {
                _lastTapTime = float.NegativeInfinity;
                Emit(RunnerCommand.UseSignature);
                return;
            }

            _lastTapTime = Time.unscaledTime;
            if (tapToJump)
            {
                Emit(RunnerCommand.Jump);
            }
        }

        private void Emit(RunnerCommand command)
        {
            CommandIssued?.Invoke(command);
        }

        // -----------------------------------------------------------------
        // Housekeeping
        // -----------------------------------------------------------------

        /// <summary>
        /// Recomputes the pixel threshold only when the screen actually changes, which on
        /// Android means a rotation or the navigation bar appearing.
        /// </summary>
        private void RefreshThreshold()
        {
            if (Screen.width == _cachedScreenWidth && Screen.height == _cachedScreenHeight)
            {
                return;
            }

            _cachedScreenWidth = Screen.width;
            _cachedScreenHeight = Screen.height;

            float shorterEdge = Mathf.Min(_cachedScreenWidth, _cachedScreenHeight);
            _thresholdPixels = Mathf.Max(8f, shorterEdge * minSwipeScreenFraction);
        }

        private void EnsureCapacity(int required)
        {
            if (_tracks.Length >= required)
            {
                return;
            }

            var grown = new SwipeTrack[required];
            Array.Copy(_tracks, grown, _tracks.Length);
            _tracks = grown;
        }

        /// <summary>One finger (or the mouse) part-way through a gesture.</summary>
        private struct SwipeTrack
        {
            public bool Active;
            public int PointerId;
            public Vector2 Start;
            public float StartTime;
            public bool Consumed;
            public float NextAllowedTime;
        }
    }
}
