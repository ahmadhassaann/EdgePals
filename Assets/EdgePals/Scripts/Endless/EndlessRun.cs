using System;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Pets;
using EdgePals.Player;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Endless
{
    /// <summary>
    /// The Endless Adventure rules on top of a normal race (P08): three hearts, a stumble
    /// costs one (a Bubble Shield absorbs the stumble, so it saves the heart), and at zero the
    /// pet gets tired and sits down - a cute end, never a failure screen - then the results.
    ///
    /// Enabled by the RaceSessionBinder for Endless sessions only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndlessRun : MonoBehaviour
    {
        [Tooltip("Hearts at the start of a run.")]
        [SerializeField]
        [Range(1, 9)]
        private int startingHearts = 3;

        [Tooltip("Seconds the pet sits tired before the results appear.")]
        [SerializeField]
        [Range(0f, 5f)]
        private float tiredSeconds = 1.8f;

        private RaceManager _manager;
        private RaceParticipant _player;
        private RunnerController _runner;
        private RaceEvents _events;
        private float _tiredTimer = -1f;

        public int Hearts { get; private set; }
        public int StartingHearts => startingHearts;
        public bool IsTired => _tiredTimer >= 0f;

        /// <summary>(hearts left, hearts at start).</summary>
        public event Action<int, int> HeartsChanged;

        /// <summary>Test and debug hook: change the hearts of a run in progress.</summary>
        public void SetHearts(int hearts)
        {
            Hearts = Mathf.Max(0, hearts);
            Publish();
        }

        /// <summary>
        /// Binds to the player once the race manager has set up the field. Start order between
        /// scene objects is not guaranteed, so this is retried each frame until it succeeds.
        /// </summary>
        private bool TryBind()
        {
            if (_player != null)
            {
                return true;
            }

            if (!ServiceLocator.TryGet(out _manager) || _manager.Player == null)
            {
                return false;
            }

            ServiceLocator.TryGet(out _events);
            _player = _manager.Player;
            _runner = _player.Runner;
            if (_runner != null)
            {
                _runner.Stumbled += HandleStumbled;
            }

            Hearts = startingHearts;
            Publish();
            return true;
        }

        private void OnDestroy()
        {
            if (_runner != null)
            {
                _runner.Stumbled -= HandleStumbled;
            }

            HeartsChanged = null;
        }

        private void HandleStumbled(ObstacleKind kind)
        {
            if (IsTired || _manager.State != RaceState.Racing)
            {
                return;
            }

            Hearts = Mathf.Max(0, Hearts - 1);
            Publish();
            if (Hearts == 0)
            {
                BeginTired();
            }
        }

        private void BeginTired()
        {
            _tiredTimer = 0f;
            _player.Halt();
            var rig = _player.GetComponent<PetRigAnimator>();
            if (rig != null)
            {
                rig.ForcedPose = PetPose.Tired;
            }

            GameLog.Info("Endless: out of hearts after " + _player.DistanceTravelled.ToString("0") + "m. Time for a rest!");
        }

        private void Update()
        {
            if (!TryBind() || !IsTired)
            {
                return;
            }

            _tiredTimer += Time.deltaTime;
            if (_tiredTimer >= tiredSeconds && _manager.State == RaceState.Racing)
            {
                _manager.EndRaceNow();
            }
        }

        private void Publish()
        {
            HeartsChanged?.Invoke(Hearts, startingHearts);
            if (_events != null && _player != null)
            {
                _events.Raise(new RaceEventData(RaceEventType.HeartsChanged, _player.RacerId, _manager.ElapsedSeconds,
                    _player.DistanceTravelled, _player.Racer != null ? _player.Racer.CurrentLane : 0, 0f, Hearts, startingHearts));
            }
        }
    }
}
