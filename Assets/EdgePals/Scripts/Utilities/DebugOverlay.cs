#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Text;
using EdgePals.Core;
using EdgePals.Race;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EdgePals.Utilities
{
    /// <summary>
    /// Developer overlay: frame rate, render cost, GC, device tier and race state.
    ///
    /// Exists only in the Editor and development builds - the whole file compiles away in a
    /// release build. It installs itself after the first scene loads, so it works whether
    /// Play was pressed in Bootstrap or straight in Race01.
    ///
    /// Toggle: F1, or a three-finger tap on a phone. F2 cycles the device tier
    /// (Auto, Low, Medium, High). F3 logs every race event to the Console. P12: F9 / F10 move
    /// "today" one day back / forward (daily missions, gift, letter hunt) - for testing only,
    /// never saved.
    ///
    /// The text is rebuilt four times a second, not every frame, and the drawing component
    /// is disabled while hidden, so a hidden overlay costs nothing and allocates nothing.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class DebugOverlay : MonoBehaviour
    {
        private const float RefreshInterval = 0.25f;
        private const float FpsWindowSeconds = 1f;

        private readonly StringBuilder _builder = new StringBuilder(512);

        private DebugOverlayView _view;
        private ProfilerRecorder _batchesRecorder;
        private ProfilerRecorder _trianglesRecorder;
        private ProfilerRecorder _gcRecorder;

        private float _refreshTimer;
        private float _windowTime;
        private int _windowFrames;
        private float _windowWorstDelta;
        private float _averageFps;
        private float _minimumFps;
        private bool _wasThreeFingers;

        private RaceEvents _loggedEvents;

        /// <summary>The text the view draws. Replaced at most four times a second.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>Extra lines from other development tools (e.g. the SIMULATED EDGE panel). Appended on each rebuild.</summary>
        public static event System.Action<StringBuilder> ExtraText;

        /// <summary>Extra keys for other development tools (F11 is free for them).</summary>
        public static event System.Action<Key> ExtraKey;

        /// <summary>True while every race event is written to the Console.</summary>
        public bool LogRaceEvents { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var overlayObject = new GameObject("[DebugOverlay]");
            DontDestroyOnLoad(overlayObject);
            overlayObject.AddComponent<DebugOverlay>();
        }

        private void Awake()
        {
            _view = gameObject.AddComponent<DebugOverlayView>();
            _view.Initialise(this);
            _view.enabled = false;
        }

        private void OnEnable()
        {
            _batchesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        private void OnDisable()
        {
            _batchesRecorder.Dispose();
            _trianglesRecorder.Dispose();
            _gcRecorder.Dispose();
            SetEventLogging(false);
        }

        private void Update()
        {
            HandleInput();
            TrackFrameRate(Time.unscaledDeltaTime);

            if (!_view.enabled && !LogRaceEvents)
            {
                return;
            }

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f)
            {
                return;
            }

            _refreshTimer = RefreshInterval;

            if (LogRaceEvents)
            {
                // A new race scene means a new hub; follow it.
                SetEventLogging(true);
            }

            if (_view.enabled)
            {
                RebuildText();
            }
        }

        // -----------------------------------------------------------------
        // Actions (also used by the view's buttons)
        // -----------------------------------------------------------------

        public void ToggleVisible()
        {
            _view.enabled = !_view.enabled;
            _refreshTimer = 0f;
        }

        /// <summary>Auto -> Low -> Medium -> High -> Auto. Works without the Bootstrap, too.</summary>
        public void CycleTier()
        {
            if (ServiceLocator.TryGet(out IDeviceTierService tiers))
            {
                if (tiers.IsAutomatic)
                {
                    tiers.SetOverride(DeviceTier.Low);
                }
                else if (tiers.CurrentTier == DeviceTier.High)
                {
                    tiers.ClearOverride();
                }
                else
                {
                    tiers.SetOverride(tiers.CurrentTier + 1);
                }
            }
            else
            {
                DeviceTier current = DeviceTierService.TierFromActiveQualityLevel();
                DeviceTier next = current == DeviceTier.High ? DeviceTier.Low : current + 1;
                DeviceTierService.ApplyQualityLevel(next);
            }

            _refreshTimer = 0f;
        }

        public void ToggleEventLogging()
        {
            LogRaceEvents = !LogRaceEvents;
            SetEventLogging(LogRaceEvents);
            GameLog.Info("Race event logging " + (LogRaceEvents ? "ON (position samples omitted)." : "OFF."));
        }

        // -----------------------------------------------------------------
        // Internals
        // -----------------------------------------------------------------

        /// <summary>
        /// P05 test keys: 1-5 give the player that power-up (catalog order: Zoomies, Bubble
        /// Shield, Paw Magnet, Spring Paws, Double Coins); 6 fully charges the signature move.
        /// </summary>
        private static void HandlePowerUpKeys(Keyboard keyboard)
        {
            int grant = -1;
            if (keyboard.digit1Key.wasPressedThisFrame) grant = 0;
            else if (keyboard.digit2Key.wasPressedThisFrame) grant = 1;
            else if (keyboard.digit3Key.wasPressedThisFrame) grant = 2;
            else if (keyboard.digit4Key.wasPressedThisFrame) grant = 3;
            else if (keyboard.digit5Key.wasPressedThisFrame) grant = 4;
            bool charge = keyboard.digit6Key.wasPressedThisFrame;
            if (grant < 0 && !charge)
            {
                return;
            }

            if (!ServiceLocator.TryGet(out RaceManager race) || race.Player == null)
            {
                return;
            }

            var powers = race.Player.GetComponent<EdgePals.PowerUps.PowerUpController>();
            if (powers == null || powers.Catalog == null)
            {
                GameLog.Warning("Debug power-up keys: the player has no PowerUpController with a catalog.");
                return;
            }

            if (charge)
            {
                powers.AddCoins(powers.State.ChargeCoins);
                return;
            }

            if (grant < powers.Catalog.PowerUps.Count)
            {
                powers.Collect(powers.Catalog.PowerUps[grant]);
            }
        }

        /// <summary>
        /// P08 debug commands until the menus exist (P10): F5 starts a Grand Prix cup (Shift+F5
        /// cycles to the next cup), F6 an Endless run, F7 a Single Race on the default track.
        /// </summary>
        private static int _debugCupIndex;

        private static void HandleSessionKeys(Keyboard keyboard)
        {
            bool cup = keyboard.f5Key.wasPressedThisFrame;
            bool endless = keyboard.f6Key.wasPressedThisFrame;
            bool single = keyboard.f7Key.wasPressedThisFrame;
            if (!cup && !endless && !single)
            {
                return;
            }

            ServiceLocator.TryGet(out EdgePals.Session.SessionCatalog catalog);
            var sessions = EdgePals.Session.SessionService.Ensure(catalog);
            catalog = sessions.Catalog;
            if (catalog == null)
            {
                GameLog.Warning("Debug session keys: no SessionCatalog (build the content, or start from Bootstrap or Race01).");
                return;
            }

            if (cup && catalog.Cups.Count > 0)
            {
                if (keyboard.shiftKey.isPressed)
                {
                    _debugCupIndex = (_debugCupIndex + 1) % catalog.Cups.Count;
                }

                sessions.StartCup(catalog.Cups[_debugCupIndex % catalog.Cups.Count]);
            }
            else if (endless)
            {
                sessions.StartEndless(catalog.EndlessTrack);
            }
            else if (single)
            {
                sessions.StartSingleRace(catalog.DefaultSingleTrack);
            }
        }

        private void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f1Key.wasPressedThisFrame)
                {
                    ToggleVisible();
                }

                if (keyboard.f2Key.wasPressedThisFrame)
                {
                    CycleTier();
                }

                if (keyboard.f3Key.wasPressedThisFrame)
                {
                    ToggleEventLogging();
                }

                HandlePowerUpKeys(keyboard);
                HandleSessionKeys(keyboard);
                HandleDateKeys(keyboard);
                if (keyboard.f11Key.wasPressedThisFrame)
                {
                    ExtraKey?.Invoke(Key.F11);
                }
            }

            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                return;
            }

            int active = 0;
            var touches = touchscreen.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].isInProgress)
                {
                    active++;
                }
            }

            bool threeFingers = active >= 3;
            if (threeFingers && !_wasThreeFingers)
            {
                ToggleVisible();
            }

            _wasThreeFingers = threeFingers;
        }

        /// <summary>P12: shift the progression date for testing daily missions and gifts.</summary>
        private static void HandleDateKeys(Keyboard keyboard)
        {
            int step = keyboard.f9Key.wasPressedThisFrame ? -1 : keyboard.f10Key.wasPressedThisFrame ? 1 : 0;
            if (step == 0)
            {
                return;
            }

            EdgePals.Progression.ProgressClock.OffsetDays += step;
            GameLog.Info("Debug date: " + EdgePals.Progression.ProgressClock.Today.ToString("yyyy-MM-dd") +
                         " (offset " + EdgePals.Progression.ProgressClock.OffsetDays + " days). Reopen the menu to see new missions.");
        }

        private void TrackFrameRate(float deltaTime)
        {
            _windowTime += deltaTime;
            _windowFrames++;
            if (deltaTime > _windowWorstDelta)
            {
                _windowWorstDelta = deltaTime;
            }

            if (_windowTime < FpsWindowSeconds)
            {
                return;
            }

            _averageFps = _windowFrames / _windowTime;
            _minimumFps = _windowWorstDelta > 0f ? 1f / _windowWorstDelta : 0f;
            _windowTime = 0f;
            _windowFrames = 0;
            _windowWorstDelta = 0f;
        }

        private void RebuildText()
        {
            StringBuilder b = _builder;
            b.Clear();

            b.Append("FPS ").Append(Mathf.RoundToInt(_averageFps))
             .Append(" avg / ").Append(Mathf.RoundToInt(_minimumFps)).Append(" min\n");

            b.Append("Batches ").Append(_batchesRecorder.Valid ? _batchesRecorder.LastValue : -1)
             .Append("  Tris ").Append(_trianglesRecorder.Valid ? _trianglesRecorder.LastValue / 1000 : -1).Append("k\n");

            b.Append("GC/frame ").Append(_gcRecorder.Valid ? _gcRecorder.LastValue : -1).Append(" B\n");

            if (ServiceLocator.TryGet(out IDeviceTierService tiers))
            {
                b.Append("Tier ").Append(tiers.CurrentTier.ToString())
                 .Append(tiers.IsAutomatic ? " (auto)" : " (override)");
            }
            else
            {
                b.Append("Tier ").Append(DeviceTierService.TierFromActiveQualityLevel().ToString()).Append(" (no bootstrap)");
            }

            b.Append("  [").Append(QualitySettings.names[QualitySettings.GetQualityLevel()]).Append("]\n");

            if (ServiceLocator.TryGet(out RaceManager race))
            {
                b.Append("Race ").Append(race.State.ToString()).Append("  t=")
                 .Append(race.ElapsedSeconds.ToString("0.0")).Append("s\n");

                RaceParticipant player = race.Player;
                if (player != null)
                {
                    float speed = player.Runner != null ? player.Runner.ForwardSpeed : 0f;
                    b.Append("You #").Append(player.Position).Append(" of ").Append(race.Participants.Count)
                     .Append("  ").Append(player.DistanceTravelled.ToString("0")).Append(" / ")
                     .Append(race.FinishDistance.ToString("0")).Append("m  ")
                     .Append(speed.ToString("0.0")).Append(" m/s\n");
                }
            }
            else
            {
                b.Append("No race in this scene\n");
            }

            b.Append("F1 hide  F2 tier  F3 log events").Append(LogRaceEvents ? " (ON)" : string.Empty);
            ExtraText?.Invoke(b);
            if (EdgePals.Progression.ProgressClock.OffsetDays != 0)
            {
                b.Append("\nDate offset ").Append(EdgePals.Progression.ProgressClock.OffsetDays).Append(" days (F9/F10)");
            }

            Text = b.ToString();
        }

        private void SetEventLogging(bool enable)
        {
            RaceEvents current = null;
            if (enable)
            {
                ServiceLocator.TryGet(out current);
            }

            if (ReferenceEquals(current, _loggedEvents))
            {
                return;
            }

            if (_loggedEvents != null)
            {
                _loggedEvents.Any -= LogEvent;
            }

            _loggedEvents = current;

            if (_loggedEvents != null)
            {
                _loggedEvents.Any += LogEvent;
            }
        }

        private static void LogEvent(RaceEventData data)
        {
            if (data.Type == RaceEventType.PositionSample)
            {
                return;
            }

            GameLog.Info("RaceEvent " + data);
        }
    }
}
#endif
