using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Scoring;
using EdgePals.Session;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>
    /// The race scene's link to progression (P12). Added by the session binder when a race
    /// belongs to a session. It counts what the results table does not (jumps, slides, golden
    /// paws and the hunt letter picked up), sets the Paw Level score multiplier on the child's
    /// pet, records and shows the Endless ghost, and banks everything when the race ends -
    /// or, if the child leaves early, keeps the paws and letter they found.
    /// No allocation per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProgressRaceTracker : MonoBehaviour
    {
        private RaceTally _tally = RaceTally.Empty;
        private RaceManager _manager;
        private RaceEvents _events;
        private ScoreSystem _scores;
        private RaceDirector _director;
        private bool _banked;
        private bool _multiplierSet;
        private bool _endless;
        private readonly GhostRun _recording = new GhostRun();
        private readonly GhostRun _best = new GhostRun();
        private float _ghostTimer;
        private Transform _ghostMarker;

        public RaceTally Tally => _tally;

        /// <summary>The ghost of the best Endless run, if one was loaded for this race.</summary>
        public GhostRun BestGhost => _best;

        public void Setup(RaceSession session, string trackId)
        {
            _tally.TrackId = trackId;
            _endless = session != null && session.Mode == GameModeType.Endless;
        }

        private void Awake()
        {
            ServiceLocator.Register(this);
        }

        private void Start()
        {
            ServiceLocator.TryGet(out _manager);
            ServiceLocator.TryGet(out _events);
            ServiceLocator.TryGet(out _scores);
            ServiceLocator.TryGet(out _director);
            if (_events != null)
            {
                _events.Any += HandleEvent;
            }

            if (_endless && _best.Load(GhostRun.FilePath))
            {
                CreateGhostMarker();
            }
        }

        private void OnDestroy()
        {
            if (_events != null)
            {
                _events.Any -= HandleEvent;
            }

            if (!_banked)
            {
                // Left before the end (menu exit): paws and letters found are still kept.
                ProfileService.Ensure().BankPickupsOnly(_tally);
            }

            if (ServiceLocator.TryGet(out ProgressRaceTracker registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<ProgressRaceTracker>();
            }
        }

        private void HandleEvent(RaceEventData data)
        {
            if (_manager == null || _manager.Player == null || data.RacerId != _manager.Player.RacerId)
            {
                return;
            }

            switch (data.Type)
            {
                case RaceEventType.Jumped:
                    _tally.Jumps++;
                    break;
                case RaceEventType.Slid:
                    _tally.Slides++;
                    break;
                case RaceEventType.GoldenPawCollected:
                    _tally.PawMask |= 1 << Mathf.Clamp(data.ValueA, 0, 7);
                    break;
                case RaceEventType.LetterCollected:
                    _tally.Letter = data.ValueA;
                    break;
            }
        }

        private void Update()
        {
            if (_manager == null || _manager.State != RaceState.Racing || _manager.Player == null)
            {
                return;
            }

            if (!_multiplierSet && _scores != null)
            {
                ScoreTracker tracker = _scores.For(_manager.Player.RacerId);
                if (tracker != null)
                {
                    tracker.BonusMultiplier = ProfileService.Ensure().ScoreMultiplier;
                    _multiplierSet = true;
                }
            }

            if (!_endless)
            {
                return;
            }

            _ghostTimer += Time.deltaTime;
            while (_ghostTimer >= GhostRun.Interval)
            {
                _ghostTimer -= GhostRun.Interval;
                _recording.Add(_manager.Player.DistanceTravelled, _manager.Player.Runner != null ? _manager.Player.Runner.CurrentLane : 1);
            }

            if (_ghostMarker != null && _director != null && _director.Config != null)
            {
                _best.Sample(_manager.ElapsedSeconds, out float distance, out int lane);
                _ghostMarker.position = new Vector3(_director.Config.GetLaneX(lane), 0f, distance);
            }
        }

        /// <summary>The best run as a soft lavender paw running ahead (or behind): race your own best.</summary>
        private void CreateGhostMarker()
        {
            if (_director == null || _director.GoldenPawPrefab == null)
            {
                return;
            }

            GameObject marker = Instantiate(_director.GoldenPawPrefab, transform);
            marker.name = "EndlessGhost";
            var pickup = marker.GetComponent<SpecialPickup>();
            if (pickup != null)
            {
                pickup.enabled = false;
            }

            var trigger = marker.GetComponent<Collider>();
            if (trigger != null)
            {
                trigger.enabled = false;
            }

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", new Color(0.72f, 0.62f, 0.98f, 1f));
            foreach (Renderer renderer in marker.GetComponentsInChildren<Renderer>())
            {
                renderer.SetPropertyBlock(block);
            }

            marker.transform.localScale = Vector3.one * 1.3f;
            _ghostMarker = marker.transform;
        }

        /// <summary>Banks a finished race through the tracker in the scene (or with nothing extra counted).</summary>
        public static RaceReward Bank(RaceResults results, RaceSession session)
        {
            ServiceLocator.TryGet(out ProgressRaceTracker tracker);
            RaceTally tally = tracker != null ? tracker._tally : RaceTally.Empty;
            if (string.IsNullOrEmpty(tally.TrackId) && results != null)
            {
                tally.TrackId = results.TrackId;
            }

            ProfileService profile = ProfileService.Ensure();
            RaceReward reward = profile.CompleteRace(results, tally, session);
            if (tracker != null)
            {
                tracker._banked = true;
                if (tracker._endless && profile.LastRaceNewBest && tracker._recording.Count > 0 && profile.IsPersistent)
                {
                    tracker._recording.Save(GhostRun.FilePath);
                    GameLog.Info("New Endless best: ghost saved (" + tracker._recording.Count + " samples).");
                }
            }

            return reward;
        }
    }
}
