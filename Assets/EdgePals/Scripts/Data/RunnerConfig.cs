using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// Everything about how the pet feels to control: speed, lanes, jump, slide and the
    /// small input-forgiveness windows that make a touch game playable by a child.
    ///
    /// Two assets decide how a race plays, and they are deliberately not the same asset:
    ///
    ///   TrackConfig  - what the track guarantees. The validator proves a track is solvable
    ///                  using its lane spacing and its action durations.
    ///   RunnerConfig - how the pet expresses those guarantees: how high the hop looks, how
    ///                  heavy the fall feels, how forgiving a mis-timed swipe is.
    ///
    /// With <see cref="FollowTrackConfigTimings"/> on (the default) the pet takes its lane,
    /// jump and slide durations from the TrackConfig it was given, so what the validator
    /// proved is exactly what the player experiences. Turn it off only for a controller-feel
    /// experiment in a scene with no track.
    /// </summary>
    [CreateAssetMenu(fileName = "RunnerConfig", menuName = "EdgePals/Player/Runner Config", order = 20)]
    public sealed class RunnerConfig : ScriptableObject
    {
        [Header("Track authority")]
        [Tooltip("Take lane change, jump and slide durations from the TrackConfig assigned to " +
                 "the runner. Leave this on: those three numbers are what TrackValidator used " +
                 "to prove the track is fair. Lane geometry always comes from the TrackConfig " +
                 "when one is assigned, whatever this is set to.")]
        [SerializeField]
        private bool followTrackConfigTimings = true;

        [Header("Forward motion")]
        [Tooltip("Take the forward speed from the RaceDirector, which ramps it across the race " +
                 "and drops it after a stumble. Off, or with no director in the scene, the pet " +
                 "runs at Forward Speed below - which is what the standalone test scene uses.")]
        [SerializeField]
        private bool useRaceDirectorSpeed = true;

        [Tooltip("Metres per second when there is no RaceDirector to ask.")]
        [SerializeField]
        [Range(2f, 20f)]
        private float forwardSpeed = 9f;

        [Tooltip("Longest simulation step, in seconds. A frame spike (a hitch, or the first " +
                 "frame after a scene load) would otherwise teleport the pet several metres " +
                 "and skip straight through a trigger volume. 0.05 = never step below 20 FPS.")]
        [SerializeField]
        [Range(0.02f, 0.25f)]
        private float maxSimulationStep = 0.05f;

        [Header("Lanes")]
        [Tooltip("Number of lanes. EdgePals is designed around 3.")]
        [SerializeField]
        [Range(3, 5)]
        private int laneCount = 3;

        [Tooltip("Metres between lane centres. Overridden by TrackConfig when one is assigned.")]
        [SerializeField]
        [Range(1.5f, 4f)]
        private float laneSpacing = 2.5f;

        [Tooltip("Seconds to cross one lane. Lower is snappier but leaves less room to change " +
                 "your mind; the validator assumes this value when it spaces obstacle rows.")]
        [SerializeField]
        [Range(0.08f, 0.6f)]
        private float laneChangeDuration = 0.22f;

        [Tooltip("Shape of the sideways move over its duration. Ease in and out reads as the " +
                 "pet leaning into the turn rather than sliding on ice.")]
        [SerializeField]
        private AnimationCurve laneChangeEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("Seconds a swipe made during a lane change is remembered for. This is what " +
                 "makes a fast left-left feel like two lanes instead of a dropped input.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float laneChangeInputBuffer = 0.25f;

        [Header("Jump")]
        [Tooltip("Peak height of the hop, in metres.")]
        [SerializeField]
        [Range(0.5f, 3f)]
        private float jumpHeight = 1.4f;

        [Tooltip("Seconds from take-off to landing. Overridden by TrackConfig when Follow " +
                 "Track Config Timings is on, because this is the number the validator uses " +
                 "to decide how much room a jumpable row needs.")]
        [SerializeField]
        [Range(0.3f, 1.5f)]
        private float jumpDuration = 0.75f;

        [Tooltip("Derive gravity from the jump height and duration, so the pet is airborne for " +
                 "exactly Jump Duration. Leave this on - it is what keeps a validated track " +
                 "fair while still letting you tune how high the hop looks.")]
        [SerializeField]
        private bool matchGravityToJumpDuration = true;

        [Tooltip("Gravity in metres/second squared, used only when the option above is off. " +
                 "Earth's 9.81 feels floaty in a runner; around 20 feels responsive.")]
        [SerializeField]
        [Range(5f, 60f)]
        private float gravity = 20f;

        [Tooltip("Gravity is multiplied by this on the way down, so the pet hangs at the top " +
                 "and drops with weight. 1 = a symmetric arc.")]
        [SerializeField]
        [Range(1f, 3f)]
        private float fallGravityMultiplier = 1.35f;

        [Tooltip("Seconds a jump swiped in mid-air or mid-slide is remembered for; it fires the " +
                 "moment the pet can act. This is how repeated swipes stay responsive without " +
                 "ever becoming a double jump.")]
        [SerializeField]
        [Range(0f, 0.4f)]
        private float jumpInputBuffer = 0.15f;

        [Header("Slide")]
        [Tooltip("Seconds the pet stays low. Overridden by TrackConfig when Follow Track Config " +
                 "Timings is on.")]
        [SerializeField]
        [Range(0.3f, 1.5f)]
        private float slideDuration = 0.6f;

        [Tooltip("How short the pet's collider and body become while sliding, as a fraction of " +
                 "standing height.")]
        [SerializeField]
        [Range(0.2f, 0.9f)]
        private float slideHeightScale = 0.45f;

        [Tooltip("Seconds a slide swiped in mid-air is remembered for; it fires on landing.")]
        [SerializeField]
        [Range(0f, 0.4f)]
        private float slideInputBuffer = 0.15f;

        public bool FollowTrackConfigTimings => followTrackConfigTimings;

        public bool UseRaceDirectorSpeed => useRaceDirectorSpeed;

        public float ForwardSpeed => forwardSpeed;

        public float MaxSimulationStep => maxSimulationStep;

        public int LaneCount => laneCount;

        public float LaneSpacing => laneSpacing;

        public float LaneChangeDuration => laneChangeDuration;

        public AnimationCurve LaneChangeEase => laneChangeEase;

        public float LaneChangeInputBuffer => laneChangeInputBuffer;

        public float JumpHeight => jumpHeight;

        public float JumpDuration => jumpDuration;

        public bool MatchGravityToJumpDuration => matchGravityToJumpDuration;

        public float Gravity => gravity;

        public float FallGravityMultiplier => fallGravityMultiplier;

        public float JumpInputBuffer => jumpInputBuffer;

        public float SlideDuration => slideDuration;

        public float SlideHeightScale => slideHeightScale;

        public float SlideInputBuffer => slideInputBuffer;
    }
}
