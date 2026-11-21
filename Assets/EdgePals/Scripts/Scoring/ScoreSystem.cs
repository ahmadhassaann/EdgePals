using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Scoring
{
    /// <summary>
    /// Keeps a <see cref="ScoreTracker"/> for every racer in the race scene, fed from the
    /// <see cref="RaceEvents"/> stream plus each racer's distance every frame. Publishes
    /// <see cref="ScoreChanged"/> (throttled) and <see cref="ComboChanged"/> as C# events and on
    /// the RaceEvents hub, and hands the final stats to the results (<see cref="IRacerStatsProvider"/>).
    ///
    /// Score never affects placing. Allocation-free per frame.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    public sealed class ScoreSystem : MonoBehaviour, IRacerStatsProvider
    {
        [Tooltip("The scoring rules.")]
        [SerializeField]
        private ScoreConfig config;

        private readonly List<ScoreTracker> _trackers = new List<ScoreTracker>(4);
        private RaceManager _manager;
        private RaceEvents _events;
        private float _throttle;
        private bool _bound;

        /// <summary>(racerId, score). At most ScoreConfig.scoreEventsPerSecond per racer.</summary>
        public event Action<int, int> ScoreChanged;

        /// <summary>(racerId, multiplier 1-5, steps). On every change.</summary>
        public event Action<int, int, int> ComboChanged;

        /// <summary>(racerId, kind, points) for every award, as it happens (HUD popups).</summary>
        public event Action<int, ScoreAwardKind, int> Awarded;

        public ScoreConfig Config => config;

        public void SetConfig(ScoreConfig scoreConfig)
        {
            config = scoreConfig;
        }

        /// <summary>The tracker for a racer slot, or null.</summary>
        public ScoreTracker For(int racerId)
        {
            return racerId >= 0 && racerId < _trackers.Count ? _trackers[racerId] : null;
        }

        private void Awake()
        {
            ServiceLocator.Register<IRacerStatsProvider>(this);
            ServiceLocator.Register(this);
        }

        private void OnDestroy()
        {
            if (_events != null)
            {
                _events.Any -= HandleEvent;
            }

            if (ServiceLocator.TryGet(out IRacerStatsProvider provider) && ReferenceEquals(provider, this))
            {
                ServiceLocator.Unregister<IRacerStatsProvider>();
            }

            if (ServiceLocator.TryGet(out ScoreSystem registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<ScoreSystem>();
            }

            ScoreChanged = null;
            ComboChanged = null;
            Awarded = null;
        }

        /// <summary>After the RaceManager has assigned racer ids and the relay has created the event hub.</summary>
        private void Start()
        {
            if (config == null || !ServiceLocator.TryGet(out _manager) || !ServiceLocator.TryGet(out _events))
            {
                GameLog.Warning("ScoreSystem needs a ScoreConfig, a RaceManager and RaceEvents. Scoring is off.", this);
                enabled = false;
                return;
            }

            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            ServiceLocator.TryGet(out RaceDirector director);
            IReadOnlyList<ObstacleRow> rows = director != null && director.Plan != null ? director.Plan.Rows : null;
            float jump = director != null && director.Config != null ? director.Config.JumpDuration : 0.75f;
            float slide = director != null && director.Config != null ? director.Config.SlideDuration : 0.6f;

            for (int i = 0; i < field.Count; i++)
            {
                var tracker = new ScoreTracker(i, config);
                tracker.Configure(rows, jump, slide);
                int racerId = i;
                tracker.Awarded += (kind, points) => Awarded?.Invoke(racerId, kind, points);
                _trackers.Add(tracker);
            }

            _events.Any += HandleEvent;
            _bound = true;
        }

        private void HandleEvent(RaceEventData data)
        {
            if (data.Type == RaceEventType.RaceStateChanged)
            {
                // A restart (back to Waiting or Countdown) starts everyone from zero.
                var state = (RaceState)data.ValueA;
                if (state == RaceState.Waiting || state == RaceState.Countdown)
                {
                    for (int i = 0; i < _trackers.Count; i++)
                    {
                        _trackers[i].Reset();
                    }
                }

                return;
            }

            // Our own events come back through Any; trackers ignore them.
            if (data.Type == RaceEventType.ScoreChanged || data.Type == RaceEventType.ComboChanged)
            {
                return;
            }

            ScoreTracker tracker = For(data.RacerId);
            if (tracker == null)
            {
                return;
            }

            tracker.Process(data);
            if (tracker.ComboDirty)
            {
                tracker.ComboDirty = false;
                PublishCombo(tracker);
            }
        }

        private void LateUpdate()
        {
            if (!_bound || _manager.State != RaceState.Racing && _manager.State != RaceState.RaceComplete)
            {
                return;
            }

            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            for (int i = 0; i < field.Count && i < _trackers.Count; i++)
            {
                _trackers[i].SetDistance(field[i].DistanceTravelled);
            }

            _throttle -= Time.deltaTime;
            if (_throttle > 0f)
            {
                return;
            }

            _throttle = 1f / Mathf.Max(1f, config.scoreEventsPerSecond);
            for (int i = 0; i < _trackers.Count; i++)
            {
                ScoreTracker tracker = _trackers[i];
                if (!tracker.ScoreDirty)
                {
                    continue;
                }

                tracker.ScoreDirty = false;
                ScoreChanged?.Invoke(tracker.RacerId, tracker.Score);
                Raise(RaceEventType.ScoreChanged, tracker, tracker.Score, tracker.ComboMultiplier);
            }
        }

        private void PublishCombo(ScoreTracker tracker)
        {
            ComboChanged?.Invoke(tracker.RacerId, tracker.ComboMultiplier, tracker.ComboSteps);
            Raise(RaceEventType.ComboChanged, tracker, tracker.ComboMultiplier, tracker.ComboSteps);
        }

        private void Raise(RaceEventType type, ScoreTracker tracker, int a, int b)
        {
            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            RaceParticipant participant = tracker.RacerId < field.Count ? field[tracker.RacerId] : null;
            _events.Raise(new RaceEventData(type, tracker.RacerId, _manager.ElapsedSeconds,
                participant != null ? participant.DistanceTravelled : 0f,
                participant != null && participant.Racer != null ? participant.Racer.CurrentLane : 0,
                participant != null && participant.Runner != null ? participant.Runner.ForwardSpeed : 0f, a, b));
        }

        public bool TryGetStats(int racerId, out RacerStats stats)
        {
            ScoreTracker tracker = For(racerId);
            if (tracker == null)
            {
                stats = default;
                return false;
            }

            stats = tracker.Stats;
            return true;
        }
    }
}
