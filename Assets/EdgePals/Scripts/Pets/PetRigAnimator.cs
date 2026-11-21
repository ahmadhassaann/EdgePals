using EdgePals.Data;
using EdgePals.Player;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.Pets
{
    /// <summary>What the pet is doing, as far as its legs and head are concerned.</summary>
    public enum PetPose
    {
        Automatic = 0,
        Idle = 1,
        Dance = 2,
        Cheer = 3,

        /// <summary>Endless out of hearts: sits down, head droops, a sleepy sway. Cute, not sad.</summary>
        Tired = 4
    }

    /// <summary>
    /// Procedural limb animation for the chibi pets: a trotting run synced to distance
    /// travelled, tucked legs in the air, a superhero stretch in a slide, a head shake on a
    /// stumble, breathing and looking around when idle, and a victory dance or a happy paw wave
    /// after the finish.
    ///
    /// Purely visual. It layers on top of <see cref="RunnerAnimationController"/>, which keeps
    /// owning the body squash, lean and tail wag, and runs after it each frame. Ears and tail
    /// bounce through <see cref="SpringBone"/>s, which run later still.
    /// </summary>
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    public sealed class PetRigAnimator : MonoBehaviour
    {
        [Header("Bones")]
        [SerializeField] private Transform body;
        [SerializeField] private Transform head;
        [SerializeField] private Transform legFrontLeft;
        [SerializeField] private Transform legFrontRight;
        [SerializeField] private Transform legBackLeft;
        [SerializeField] private Transform legBackRight;

        [Header("Run")]
        [Tooltip("Steps per metre. Matches RunnerAnimationController so feet and bob agree.")]
        [SerializeField]
        [Range(0.1f, 1f)]
        private float stridesPerMetre = 0.38f;

        [Tooltip("Leg swing either side of straight down, in degrees.")]
        [SerializeField]
        [Range(0f, 70f)]
        private float legSwingDegrees = 40f;

        [Tooltip("Head nod while running, in degrees.")]
        [SerializeField]
        [Range(0f, 20f)]
        private float headNodDegrees = 5f;

        [Header("Personality")]
        [Tooltip("The victory dance.")]
        [SerializeField]
        private PetDance dance;

        [Tooltip("Force a pose (menus, podiums). Automatic follows the race.")]
        [SerializeField]
        private PetPose forcedPose = PetPose.Automatic;

        private RunnerController _runner;
        private RaceParticipant _participant;
        private Quaternion _headRest;
        private Quaternion _legFLRest;
        private Quaternion _legFRRest;
        private Quaternion _legBLRest;
        private Quaternion _legBRRest;
        private float _stumbleTimer;
        private float _poseTime;
        private PetPose _lastPose;
        private PetDance _ownDance;
        private bool _ownsBody;
        private Vector3 _bodyRestPosition;
        private Quaternion _bodyRestRotation;

        /// <summary>Pose override for menus and podiums. Automatic gives control back to the race.</summary>
        public PetPose ForcedPose
        {
            get => forcedPose;
            set => forcedPose = value;
        }

        /// <summary>The victory dance in use (the wardrobe can teach another one, P10).</summary>
        public PetDance Dance
        {
            get => dance;
            set => dance = value;
        }

        /// <summary>Back to the pet's own dance.</summary>
        public void ResetDance()
        {
            dance = _ownDance;
        }

        public void Configure(Transform bodyBone, Transform headBone, Transform fl, Transform fr, Transform bl, Transform br, PetDance victoryDance)
        {
            body = bodyBone;
            head = headBone;
            legFrontLeft = fl;
            legFrontRight = fr;
            legBackLeft = bl;
            legBackRight = br;
            dance = victoryDance;
        }

        private void Awake()
        {
            _runner = GetComponent<RunnerController>();
            _participant = GetComponent<RaceParticipant>();
            _ownDance = dance;

            // A menu or podium pet has no RunnerAnimationController resetting the body every
            // frame, so the turns and hops below would pile up; this resets it itself.
            _ownsBody = GetComponent<RunnerAnimationController>() == null;
            _bodyRestPosition = body != null ? body.localPosition : Vector3.zero;
            _bodyRestRotation = body != null ? body.localRotation : Quaternion.identity;
            _headRest = head != null ? head.localRotation : Quaternion.identity;
            _legFLRest = Rest(legFrontLeft);
            _legFRRest = Rest(legFrontRight);
            _legBLRest = Rest(legBackLeft);
            _legBRRest = Rest(legBackRight);
        }

        private void OnEnable()
        {
            if (_runner != null)
            {
                _runner.Stumbled += HandleStumbled;
            }
        }

        private void OnDisable()
        {
            if (_runner != null)
            {
                _runner.Stumbled -= HandleStumbled;
            }
        }

        private static Quaternion Rest(Transform bone)
        {
            return bone != null ? bone.localRotation : Quaternion.identity;
        }

        private void HandleStumbled(ObstacleKind kind)
        {
            _stumbleTimer = 0.45f;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (_ownsBody && body != null)
            {
                body.localPosition = _bodyRestPosition;
                body.localRotation = _bodyRestRotation;
            }

            PetPose pose = ResolvePose();
            if (pose != _lastPose)
            {
                _poseTime = 0f;
                _lastPose = pose;
            }

            _poseTime += deltaTime;

            switch (pose)
            {
                case PetPose.Dance:
                    AnimateDance(_poseTime);
                    break;
                case PetPose.Cheer:
                    AnimateCheer(_poseTime);
                    break;
                case PetPose.Idle:
                    AnimateIdle(_poseTime);
                    break;
                case PetPose.Tired:
                    AnimateTired(_poseTime);
                    break;
                default:
                    AnimateRace(deltaTime);
                    break;
            }
        }

        private PetPose ResolvePose()
        {
            if (forcedPose != PetPose.Automatic)
            {
                return forcedPose;
            }

            if (_participant != null && _participant.HasFinished)
            {
                return _participant.Position == 1 ? PetPose.Dance : PetPose.Cheer;
            }

            if (_runner == null || _runner.ForwardSpeed < 0.5f)
            {
                return PetPose.Idle;
            }

            return PetPose.Automatic;
        }

        // -----------------------------------------------------------------
        // Race
        // -----------------------------------------------------------------

        private void AnimateRace(float deltaTime)
        {
            float phase = _runner.DistanceTravelled * stridesPerMetre * Mathf.PI * 2f;
            float front;
            float back;

            if (_runner.IsSliding)
            {
                // Superhero stretch: front paws reach forward, back paws trail.
                front = -75f;
                back = 70f;
                SetLegs(front, front, back, back);
            }
            else if (_runner.IsJumping)
            {
                // Tucked hop.
                front = -45f;
                back = 45f;
                SetLegs(front, front, back, back);
            }
            else
            {
                // Trot: diagonal pairs move together.
                float a = Mathf.Sin(phase) * legSwingDegrees;
                SetLegs(a, -a, -a, a);
            }

            float nod = Mathf.Sin(phase * 2f) * headNodDegrees;
            float shake = 0f;
            if (_stumbleTimer > 0f)
            {
                _stumbleTimer -= deltaTime;
                shake = Mathf.Sin(_stumbleTimer * 45f) * 18f * Mathf.Clamp01(_stumbleTimer / 0.45f);
            }

            SetHead(nod, shake, 0f);
        }

        // -----------------------------------------------------------------
        // Idle, dances, cheers
        // -----------------------------------------------------------------

        private void AnimateIdle(float t)
        {
            SetLegs(0f, 0f, 0f, 0f);
            SetHead(Mathf.Sin(t * 1.3f) * 3f, Mathf.Sin(t * 0.6f) * 14f, Mathf.Sin(t * 0.9f) * 4f);
        }

        /// <summary>Sits down on its back legs, front paws straight, head nodding sleepily with a little yawn tilt.</summary>
        private void AnimateTired(float t)
        {
            float settle = Mathf.Clamp01(t / 0.6f);
            float sway = Mathf.Sin(t * 1.6f);
            SetLegs(-8f * settle, -8f * settle, 80f * settle, 80f * settle);
            SetHead(18f * settle + sway * 4f, sway * 6f, Mathf.Sin(t * 0.8f) * 8f * settle);
            Hop(-0.12f * settle);
        }

        private void AnimateCheer(float t)
        {
            // A happy alternating paw wave and a little hop every second.
            float wave = Mathf.Sin(t * 9f);
            SetLegs(-60f - wave * 25f, -60f + wave * 25f, 0f, 0f);
            SetHead(-6f, 0f, Mathf.Sin(t * 3f) * 10f);
            Hop(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)) * 0.12f);
        }

        private void AnimateDance(float t)
        {
            switch (dance)
            {
                case PetDance.Spin:
                    TurnBody(Mathf.Repeat(t / 1.2f, 1f) * 360f, 0f);
                    Hop(Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.6f)) * 0.25f);
                    SetLegs(-30f, -30f, 30f, 30f);
                    SetHead(-8f, 0f, 0f);
                    break;
                case PetDance.TailSwirl:
                    TurnBody(Mathf.Sin(t * 3f) * 25f, Mathf.Sin(t * 6f) * 8f);
                    SetHead(-5f, 0f, Mathf.Sin(t * 3f) * 18f);
                    SetLegs(Mathf.Sin(t * 6f) * 20f, -Mathf.Sin(t * 6f) * 20f, 0f, 0f);
                    break;
                case PetDance.BunnyHops:
                    float hop = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2.5f));
                    Hop(hop * 0.4f);
                    SetLegs(-40f * hop, -40f * hop, 40f * hop, 40f * hop);
                    SetHead(-10f * hop, 0f, 0f);
                    break;
                case PetDance.HappyJump:
                    // One big joyful jump with a full turn in the air, then a little settle.
                    float cycle = Mathf.Repeat(t, 1.4f) / 1.4f;
                    float air = Mathf.Clamp01(cycle / 0.6f);
                    Hop(Mathf.Sin(air * Mathf.PI) * 0.55f);
                    TurnBody(air * 360f, 0f);
                    SetLegs(-55f * Mathf.Sin(air * Mathf.PI), -55f * Mathf.Sin(air * Mathf.PI), 35f, 35f);
                    SetHead(-12f, 0f, 0f);
                    break;
                case PetDance.Shimmy:
                    // Side to side with a shoulder shake and a head bob.
                    TurnBody(0f, Mathf.Sin(t * 14f) * 12f);
                    if (body != null)
                    {
                        body.localPosition += new Vector3(Mathf.Sin(t * 4f) * 0.12f, 0f, 0f);
                    }
                    SetLegs(Mathf.Sin(t * 14f) * 18f, -Mathf.Sin(t * 14f) * 18f, -Mathf.Sin(t * 14f) * 10f, Mathf.Sin(t * 14f) * 10f);
                    SetHead(Mathf.Sin(t * 8f) * 8f, Mathf.Sin(t * 4f) * 18f, 0f);
                    break;
                default:
                    TurnBody(Mathf.Sin(t * 10f) * 15f, Mathf.Sin(t * 10f) * 6f);
                    SetLegs(Mathf.Sin(t * 10f) * 25f, -Mathf.Sin(t * 10f) * 25f, 0f, 0f);
                    SetHead(0f, Mathf.Sin(t * 10f) * 12f, 0f);
                    break;
            }
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private void SetLegs(float frontLeft, float frontRight, float backLeft, float backRight)
        {
            SetLeg(legFrontLeft, _legFLRest, frontLeft);
            SetLeg(legFrontRight, _legFRRest, frontRight);
            SetLeg(legBackLeft, _legBLRest, backLeft);
            SetLeg(legBackRight, _legBRRest, backRight);
        }

        private static void SetLeg(Transform leg, Quaternion rest, float pitch)
        {
            if (leg != null)
            {
                leg.localRotation = rest * Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void SetHead(float pitch, float yaw, float roll)
        {
            if (head != null)
            {
                head.localRotation = _headRest * Quaternion.Euler(pitch, yaw, roll);
            }
        }

        /// <summary>Adds a turn on top of whatever RunnerAnimationController set this frame.</summary>
        private void TurnBody(float yaw, float roll)
        {
            if (body != null)
            {
                body.localRotation *= Quaternion.Euler(0f, yaw, roll);
            }
        }

        private void Hop(float height)
        {
            if (body != null)
            {
                body.localPosition += new Vector3(0f, height, 0f);
            }
        }
    }
}
