using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Race;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.Visuals
{
    /// <summary>
    /// P15 juice for the child's own pet, driven only by the race's public events:
    /// sparkles on coins and stars, little stars over the head on an "oops", confetti at
    /// checkpoints and the finish, butterflies that flutter up as the pet runs by, a camera punch
    /// when a power-up starts, coins that snap into the pet over the last stretch, and a short
    /// photo-finish slow-motion in a close race.
    ///
    /// Everything shares ONE pooled world-space particle system (one draw call), fed with
    /// <see cref="ParticleSystem.Emit(ParticleSystem.EmitParams, int)"/> - a struct, so nothing
    /// is allocated in a race. Counts scale with the device tier; Reduce Motion turns off the
    /// camera punch, the slow-motion and the screen shake.
    ///
    /// The photo-finish slow-motion is visual only: the race clock runs on game time, so every
    /// finishing time and place is exactly what it would have been. It never runs online.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RaceJuice : MonoBehaviour
    {
        [Tooltip("The shared effect particle system (world space, no emission of its own, max ~96 particles).")]
        [SerializeField]
        private ParticleSystem effects;

        [Tooltip("The race camera (punch on power-ups, Reduce Motion).")]
        [SerializeField]
        private RaceCameraFollow cameraFollow;

        [Tooltip("Roadside props that wobble as the pet passes (off on Low tier and with Reduce Motion).")]
        [SerializeField]
        private PropWobbler propWobbler;

        [Tooltip("Field of view kick, in degrees, when a power-up starts.")]
        [SerializeField]
        [Range(0f, 12f)]
        private float powerUpPunchDegrees = 6f;

        [Tooltip("Confetti pieces at a checkpoint (Medium tier; Low gets half, High one and a half).")]
        [SerializeField]
        [Range(0, 60)]
        private int checkpointConfetti = 22;

        [Tooltip("Confetti pieces at the finish.")]
        [SerializeField]
        [Range(0, 90)]
        private int finishConfetti = 40;

        [Tooltip("Seconds between butterfly groups (Medium and High tier only).")]
        [SerializeField]
        [Range(1f, 20f)]
        private float butterflyEverySeconds = 5f;

        [Tooltip("Distance from the track centre where butterflies rest, in metres.")]
        [SerializeField]
        [Range(2f, 10f)]
        private float butterflySideDistance = 5.2f;

        [Tooltip("Photo finish: a rival this close (metres) when the child crosses the line slows the moment down.")]
        [SerializeField]
        [Range(0f, 5f)]
        private float photoFinishMetres = 2f;

        [Tooltip("Photo finish: real seconds of slow motion (the brief asks for 0.3).")]
        [SerializeField]
        [Range(0.1f, 1f)]
        private float photoFinishSeconds = 0.3f;

        [Tooltip("Photo finish: game speed during the slow motion.")]
        [SerializeField]
        [Range(0.1f, 1f)]
        private float photoFinishTimeScale = 0.35f;

        private static readonly Color Gold = new Color(1f, 0.84f, 0.25f);
        private static readonly Color[] Confetti =
        {
            new Color(0.45f, 0.86f, 0.70f), new Color(0.40f, 0.72f, 0.98f), new Color(1f, 0.84f, 0.25f),
            new Color(1f, 0.48f, 0.42f), new Color(0.70f, 0.58f, 0.95f)
        };

        private RaceManager _manager;
        private RaceEvents _events;
        private RaceParticipant _player;
        private Transform _playerTransform;
        private EdgePals.Player.RunnerAnimationController _animation;
        private float _amount = 1f;
        private bool _butterflies = true;
        private bool _reduceMotion;
        private bool _online;
        private bool _ready;
        private float _butterflyTimer;
        private float _slowTimer;

        public void EditorSetup(ParticleSystem system, RaceCameraFollow follow, PropWobbler wobbler)
        {
            effects = system;
            cameraFollow = follow;
            propWobbler = wobbler;
        }

        /// <summary>Particles emitted this race (tests).</summary>
        public int EmittedCount { get; private set; }

        /// <summary>True while the photo-finish slow motion runs.</summary>
        public bool InPhotoFinish => _slowTimer > 0f;

        /// <summary>Times the photo finish has played (tests).</summary>
        public int PhotoFinishCount { get; private set; }

        private void OnDestroy()
        {
            if (_events != null)
            {
                _events.Any -= HandleEvent;
            }

            if (_slowTimer > 0f && !RacePause.IsPaused)
            {
                Time.timeScale = 1f;
            }
        }

        private void TryReady()
        {
            if (!ServiceLocator.TryGet(out _manager) || !ServiceLocator.TryGet(out _events) || _manager.Player == null ||
                _manager.Player.RacerId < 0)
            {
                return;
            }

            _player = _manager.Player;
            _playerTransform = _player.transform;
            _animation = _player.GetComponent<EdgePals.Player.RunnerAnimationController>();

            DeviceTier tier = ServiceLocator.TryGet(out IDeviceTierService tiers) ? tiers.CurrentTier : DeviceTier.Medium;
            _amount = tier == DeviceTier.Low ? 0.5f : tier == DeviceTier.High ? 1.5f : 1f;
            _butterflies = tier != DeviceTier.Low;
            _reduceMotion = ServiceLocator.TryGet(out ISettingsService settings) && settings.ReduceMotion;
            _online = ServiceLocator.TryGet(out SessionService sessions) && sessions.Current != null && sessions.Current.IsOnline;

            if (cameraFollow != null)
            {
                cameraFollow.ReduceMotion = _reduceMotion;
            }

            if (propWobbler != null)
            {
                propWobbler.Target = tier != DeviceTier.Low && !_reduceMotion ? _playerTransform : null;
            }

            if (ServiceLocator.TryGet(out CollectibleAnimationDriver driver))
            {
                driver.SnapTarget = _playerTransform;
            }

            _events.Any += HandleEvent;
            _butterflyTimer = butterflyEverySeconds * 0.5f;
            _ready = true;
        }

        private void Update()
        {
            if (!_ready)
            {
                TryReady();
                return;
            }

            if (_slowTimer > 0f)
            {
                _slowTimer -= Time.unscaledDeltaTime;
                if (_slowTimer <= 0f && !RacePause.IsPaused)
                {
                    Time.timeScale = 1f;
                }
            }

            if (_butterflies && _manager.State == RaceState.Racing && !_player.HasFinished)
            {
                _butterflyTimer -= Time.deltaTime;
                if (_butterflyTimer <= 0f)
                {
                    _butterflyTimer = butterflyEverySeconds * Random.Range(0.7f, 1.3f);
                    EmitButterflies();
                }
            }
        }

        private void HandleEvent(RaceEventData e)
        {
            if (e.RacerId != _player.RacerId)
            {
                return;
            }

            Vector3 at = _playerTransform.position;
            switch (e.Type)
            {
                case RaceEventType.CoinCollected:
                    Burst(at + new Vector3(0f, 0.9f, 0.4f), 3, Gold, 0.18f, 1.6f, 0.35f);
                    break;
                case RaceEventType.StarCollected:
                case RaceEventType.GoldenPawCollected:
                case RaceEventType.LetterCollected:
                    Burst(at + new Vector3(0f, 1f, 0.4f), 7, Gold, 0.24f, 2.4f, 0.5f);
                    break;
                case RaceEventType.ObstacleHit:
                    OopsStars(at + new Vector3(0f, 1.35f, 0f));
                    break;
                case RaceEventType.CheckpointReached:
                    ConfettiBurst(at + new Vector3(0f, 2.2f, 4f), checkpointConfetti);
                    break;
                case RaceEventType.PowerUpStarted:
                case RaceEventType.SignatureUsed:
                    if (cameraFollow != null)
                    {
                        cameraFollow.Punch(powerUpPunchDegrees);
                    }

                    Burst(at + new Vector3(0f, 0.8f, 0f), 6, Confetti[(e.ValueA & 0x7fffffff) % Confetti.Length], 0.22f, 2.8f, 0.45f);
                    break;
                case RaceEventType.RacerFinished:
                    ConfettiBurst(at + new Vector3(0f, 2.5f, 3f), finishConfetti);
                    if (_animation != null)
                    {
                        _animation.PlayFinishLeap();
                    }

                    TryPhotoFinish();
                    break;
            }
        }

        // -----------------------------------------------------------------
        // Effects
        // -----------------------------------------------------------------

        private void Burst(Vector3 position, int count, Color color, float size, float speed, float lifetime)
        {
            if (effects == null)
            {
                return;
            }

            int n = Mathf.Max(1, Mathf.RoundToInt(count * _amount));
            var p = new ParticleSystem.EmitParams { startColor = color, startSize = size, startLifetime = lifetime, applyShapeToPosition = false };
            for (int i = 0; i < n; i++)
            {
                p.position = position;
                p.velocity = Random.onUnitSphere * speed + Vector3.up * speed * 0.5f;
                effects.Emit(p, 1);
            }

            EmittedCount += n;
        }

        /// <summary>A little ring of gold stars over the head that drifts up: "oops!".</summary>
        private void OopsStars(Vector3 head)
        {
            if (effects == null)
            {
                return;
            }

            const int count = 5;
            var p = new ParticleSystem.EmitParams { startColor = Gold, startSize = 0.2f, startLifetime = 0.8f, applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                var ring = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                p.position = head + ring * 0.35f;
                p.velocity = new Vector3(-ring.z, 0f, ring.x) * 1.4f + Vector3.up * 0.6f;
                effects.Emit(p, 1);
            }

            EmittedCount += count;
        }

        private void ConfettiBurst(Vector3 position, int count)
        {
            if (effects == null)
            {
                return;
            }

            int n = Mathf.RoundToInt(count * _amount);
            var p = new ParticleSystem.EmitParams { startSize = 0.16f, startLifetime = 1.4f, applyShapeToPosition = false };
            for (int i = 0; i < n; i++)
            {
                p.startColor = Confetti[i % Confetti.Length];
                p.position = position + Random.insideUnitSphere * 0.8f;
                p.velocity = new Vector3(Random.Range(-3f, 3f), Random.Range(2f, 5f), Random.Range(-1f, 3f));
                effects.Emit(p, 1);
            }

            EmittedCount += n;
        }

        /// <summary>Three butterflies take off from the verge just ahead, as if startled by the pet.</summary>
        private void EmitButterflies()
        {
            if (effects == null)
            {
                return;
            }

            float side = Random.value < 0.5f ? -1f : 1f;
            Vector3 origin = new Vector3(side * butterflySideDistance, 0.5f, _playerTransform.position.z + 6f);
            var p = new ParticleSystem.EmitParams { startSize = 0.22f, startLifetime = 2.2f, applyShapeToPosition = false };
            for (int i = 0; i < 3; i++)
            {
                p.startColor = i == 1 ? Confetti[3] : Confetti[4];
                p.position = origin + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0f, 0.4f), Random.Range(-1f, 1f));
                p.velocity = new Vector3(side * Random.Range(0.8f, 1.8f), Random.Range(1.2f, 2.2f), Random.Range(0f, 2f));
                effects.Emit(p, 1);
            }

            EmittedCount += 3;
        }

        private void TryPhotoFinish()
        {
            if (_reduceMotion || _online || RacePause.IsPaused || _manager.IsEndless)
            {
                return;
            }

            float line = _player.DistanceTravelled;
            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            bool close = false;
            for (int i = 0; i < field.Count; i++)
            {
                RaceParticipant rival = field[i];
                if (rival != null && rival != _player && Mathf.Abs(rival.DistanceTravelled - line) <= photoFinishMetres)
                {
                    close = true;
                    break;
                }
            }

            if (!close)
            {
                return;
            }

            PhotoFinishCount++;
            _slowTimer = photoFinishSeconds;
            Time.timeScale = photoFinishTimeScale;
        }
    }
}
