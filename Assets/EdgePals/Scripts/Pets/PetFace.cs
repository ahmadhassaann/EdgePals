using EdgePals.Data;
using EdgePals.Player;
using EdgePals.Race;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Pets
{
    /// <summary>Face frames in the shared face atlas (Art/Textures/Generated/T_PetFace.png).</summary>
    public enum PetExpression
    {
        Neutral = 0,
        Blink = 1,
        Happy = 2,
        Focused = 3,
        Oops = 4,
        Celebrate = 5
    }

    /// <summary>
    /// The pet's face: big glossy eyes that blink every few seconds, and a handful of
    /// expressions - focused while racing, happy on a pickup, "oops" on a stumble, celebrating
    /// at the finish. Each expression is a cell of one face atlas; switching is a single float
    /// on the pet's material, set only when the face actually changes.
    ///
    /// Blink timing is seeded per pet, so a replayed race blinks the same way.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PetFace : MonoBehaviour
    {
        private static readonly int FaceFrameId = Shader.PropertyToID("_FaceFrame");

        [Tooltip("Shortest gap between blinks, in seconds.")]
        [SerializeField]
        [Range(0.5f, 5f)]
        private float minBlinkInterval = 2f;

        [Tooltip("Longest gap between blinks, in seconds.")]
        [SerializeField]
        [Range(1f, 8f)]
        private float maxBlinkInterval = 5f;

        [Tooltip("How long the eyes stay shut, in seconds.")]
        [SerializeField]
        [Range(0.05f, 0.4f)]
        private float blinkDuration = 0.12f;

        [Tooltip("How long a reaction (happy, oops) shows before the face returns to normal.")]
        [SerializeField]
        [Range(0.2f, 2f)]
        private float reactionSeconds = 0.7f;

        private PetFur _fur;
        private RunnerController _runner;
        private RaceParticipant _participant;
        private SeededRandom _random;
        private float _blinkTimer;
        private float _blinkCountdown;
        private float _reactionTimer;
        private PetExpression _reaction;
        private int _shownFrame = -1;

        /// <summary>Forces an expression (menus); null hands control back to the race.</summary>
        public PetExpression? Override { get; set; }

        private void Awake()
        {
            _fur = GetComponent<PetFur>();
            _runner = GetComponent<RunnerController>();
            _participant = GetComponent<RaceParticipant>();
            _random = new SeededRandom(SeedUtility.StableHash(gameObject.name));
            _blinkCountdown = _random.Range(minBlinkInterval, maxBlinkInterval);
        }

        private void OnEnable()
        {
            if (_runner != null)
            {
                _runner.Stumbled += HandleStumbled;
                _runner.Collected += HandleCollected;
            }
        }

        private void OnDisable()
        {
            if (_runner != null)
            {
                _runner.Stumbled -= HandleStumbled;
                _runner.Collected -= HandleCollected;
            }
        }

        private void HandleStumbled(ObstacleKind kind)
        {
            React(PetExpression.Oops);
        }

        private void HandleCollected(CollectibleKind kind)
        {
            if (_reaction != PetExpression.Oops || _reactionTimer <= 0f)
            {
                React(PetExpression.Happy);
            }
        }

        private void React(PetExpression expression)
        {
            _reaction = expression;
            _reactionTimer = reactionSeconds;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (_reactionTimer > 0f)
            {
                _reactionTimer -= deltaTime;
            }

            _blinkCountdown -= deltaTime;
            if (_blinkCountdown <= 0f)
            {
                _blinkTimer = blinkDuration;
                _blinkCountdown = _random.Range(minBlinkInterval, maxBlinkInterval);
            }

            if (_blinkTimer > 0f)
            {
                _blinkTimer -= deltaTime;
            }

            PetExpression face = Override ?? ResolveExpression();

            // Blinks only show over open-eyed faces; happy and celebrating eyes are already closed arcs or stars.
            if (_blinkTimer > 0f && (face == PetExpression.Neutral || face == PetExpression.Focused))
            {
                face = PetExpression.Blink;
            }

            Show((int)face);
        }

        private PetExpression ResolveExpression()
        {
            if (_participant != null && _participant.HasFinished)
            {
                return _participant.Position <= 2 ? PetExpression.Celebrate : PetExpression.Happy;
            }

            if (_reactionTimer > 0f)
            {
                return _reaction;
            }

            return _runner != null && _runner.ForwardSpeed > 0.5f ? PetExpression.Focused : PetExpression.Neutral;
        }

        private void Show(int frame)
        {
            if (frame == _shownFrame || _fur == null || _fur.Material == null)
            {
                return;
            }

            _shownFrame = frame;
            _fur.Material.SetFloat(FaceFrameId, frame);
        }
    }
}
