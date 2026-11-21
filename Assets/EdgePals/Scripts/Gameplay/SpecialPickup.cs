using EdgePals.Core;
using EdgePals.Player;
using EdgePals.Race;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// A golden paw (album sticker) or a P-A-W-S letter (weekly hunt) on the track (P12).
    /// Only the child's own pet can pick it up - rivals and other players' pets pass through -
    /// and it raises a plain event the progression tracker banks at the end of the race.
    /// Pooled by the <see cref="TrackStreamer"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SphereCollider))]
    public sealed class SpecialPickup : MonoBehaviour
    {
        private static readonly string[] Letters = { "P", "A", "W", "S" };

        [Tooltip("Everything visible; hidden once picked up.")]
        [SerializeField]
        private GameObject visualRoot;

        [Tooltip("Letter text (letters only).")]
        [SerializeField]
        private TMPro.TMP_Text letterText;

        [Tooltip("Gentle bob height in metres (visual only; the trigger stays put).")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float bobAmplitude = 0.12f;

        [Tooltip("Turn speed of the visual in degrees per second.")]
        [SerializeField]
        private float spinDegreesPerSecond = 90f;

        private SpecialPickupKind _kind;
        private int _index;
        private bool _taken;
        private Vector3 _rest;
        private float _phase;

        public SpecialPickupKind Kind => _kind;

        public int Index => _index;

        public void EditorSetup(GameObject visual, TMPro.TMP_Text text)
        {
            visualRoot = visual;
            letterText = text;
        }

        public void Configure(SpecialPickupKind kind, int index)
        {
            _kind = kind;
            _index = index;
            _taken = false;
            if (visualRoot != null)
            {
                visualRoot.SetActive(true);
                _rest = visualRoot.transform.localPosition;
            }

            if (letterText != null && kind == SpecialPickupKind.Letter && index >= 0 && index < Letters.Length)
            {
                letterText.text = Letters[index];
            }

            _phase = transform.position.z * 0.41f;
        }

        private void Awake()
        {
            EdgePals.Core.PhysicsLayers.MakeTrackTrigger(gameObject);
            GetComponent<SphereCollider>().isTrigger = true;
        }

        private void OnDisable()
        {
            _taken = false;
            if (visualRoot != null)
            {
                visualRoot.transform.localPosition = _rest;
            }
        }

        private void Update()
        {
            if (_taken || visualRoot == null)
            {
                return;
            }

            float time = Time.time;
            Transform visual = visualRoot.transform;
            visual.localPosition = _rest + new Vector3(0f, Mathf.Sin(time * 2f + _phase) * bobAmplitude, 0f);
            visual.localRotation = Quaternion.Euler(0f, time * spinDegreesPerSecond + _phase * 57f, 0f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_taken)
            {
                return;
            }

            var runner = other.GetComponentInParent<RunnerController>();
            if (runner == null || !runner.IsPlayerControlled || runner.IsPuppet)
            {
                return;
            }

            _taken = true;
            if (visualRoot != null)
            {
                visualRoot.SetActive(false);
            }

            var participant = runner.GetComponent<RaceParticipant>();
            if (ServiceLocator.TryGet(out RaceEvents events))
            {
                RaceEventType type = _kind == SpecialPickupKind.Letter ? RaceEventType.LetterCollected : RaceEventType.GoldenPawCollected;
                events.Raise(new RaceEventData(type, participant != null ? participant.RacerId : 0, 0f, runner.DistanceTravelled,
                    runner.CurrentLane, runner.ForwardSpeed, _index));
            }
        }
    }
}
