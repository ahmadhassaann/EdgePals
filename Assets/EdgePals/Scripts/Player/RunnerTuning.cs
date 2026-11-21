using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>
    /// The resolved, ready-to-use numbers the controller runs on, worked out once when the
    /// race starts from a <see cref="RunnerConfig"/> and, when there is one, the
    /// <see cref="TrackConfig"/> the track was validated against.
    ///
    /// It exists so the sub-controllers (lane, jump, slide) never have to know that two
    /// config assets exist or which one wins. They are handed plain numbers, and are simple
    /// to reason about because of it.
    ///
    /// Built once in Start. Nothing here allocates or reads an asset per frame.
    /// </summary>
    public sealed class RunnerTuning
    {
        public readonly int LaneCount;
        public readonly float LaneSpacing;
        public readonly float LaneChangeDuration;
        public readonly float LaneChangeInputBuffer;
        public readonly AnimationCurve LaneChangeEase;

        public readonly float JumpHeight;
        public readonly float JumpDuration;
        public readonly float JumpInputBuffer;

        /// <summary>Upward speed at take-off, in metres/second.</summary>
        public readonly float TakeoffVelocity;

        /// <summary>Downward acceleration while the pet is still rising.</summary>
        public readonly float RiseGravity;

        /// <summary>Downward acceleration once the pet is falling, so the arc has weight.</summary>
        public readonly float FallGravity;

        public readonly float SlideDuration;
        public readonly float SlideHeightScale;
        public readonly float SlideInputBuffer;

        public readonly float MaxSimulationStep;

        /// <summary>True when the timings came from the TrackConfig rather than the RunnerConfig.</summary>
        public readonly bool TimingsFromTrack;

        public RunnerTuning(RunnerConfig config, TrackConfig trackConfig)
            : this(config, trackConfig, null)
        {
        }

        /// <summary>
        /// Resolves the tuning with a pet's handling on top. <paramref name="petStats"/> must
        /// already be clamped to the fair envelope (PetStats.Clamped): it may only make lane
        /// changes and slides quicker, buffers longer, and change the visual jump height.
        /// Jump airtime always stays the validated one, because gravity is solved from it.
        /// </summary>
        public RunnerTuning(RunnerConfig config, TrackConfig trackConfig, PetStats? petStats)
        {
            // Lane geometry always follows the track when there is one: the pet has to stand
            // where the obstacles were authored, whatever the feel settings say.
            bool hasTrack = trackConfig != null;
            bool useTrackTimings = hasTrack && config.FollowTrackConfigTimings;

            LaneCount = hasTrack ? trackConfig.LaneCount : config.LaneCount;
            LaneSpacing = hasTrack ? trackConfig.LaneWidth : config.LaneSpacing;

            LaneChangeDuration = useTrackTimings ? trackConfig.LaneChangeDuration : config.LaneChangeDuration;
            JumpDuration = useTrackTimings ? trackConfig.JumpDuration : config.JumpDuration;
            SlideDuration = useTrackTimings ? trackConfig.SlideDuration : config.SlideDuration;
            TimingsFromTrack = useTrackTimings;

            LaneChangeEase = config.LaneChangeEase;
            LaneChangeInputBuffer = config.LaneChangeInputBuffer;
            JumpHeight = Mathf.Max(0.05f, config.JumpHeight);
            JumpInputBuffer = config.JumpInputBuffer;
            SlideHeightScale = config.SlideHeightScale;
            SlideInputBuffer = config.SlideInputBuffer;
            MaxSimulationStep = Mathf.Max(0.01f, config.MaxSimulationStep);

            if (petStats.HasValue)
            {
                PetStats stats = petStats.Value;
                LaneChangeDuration *= stats.laneChangeDuration;
                SlideDuration *= stats.slideDuration;
                JumpHeight = Mathf.Max(0.05f, stats.jumpHeight);
                JumpInputBuffer *= stats.inputBuffer;
                SlideInputBuffer *= stats.inputBuffer;
                LaneChangeInputBuffer *= stats.inputBuffer;
            }

            SolveJump(
                JumpHeight,
                JumpDuration,
                config.FallGravityMultiplier,
                config.MatchGravityToJumpDuration ? 0f : config.Gravity,
                out TakeoffVelocity,
                out RiseGravity,
                out FallGravity);
        }

        /// <summary>Index of the middle lane, where the pet starts.</summary>
        public int CentreLane => LaneCount / 2;

        /// <summary>
        /// World X of a lane centre. Deliberately the same formula as
        /// <see cref="TrackConfig.GetLaneX"/>, so the pet lines up with authored obstacles.
        /// </summary>
        public float GetLaneX(int laneIndex)
        {
            return (laneIndex - (LaneCount - 1) * 0.5f) * LaneSpacing;
        }

        public bool IsValidLane(int laneIndex)
        {
            return laneIndex >= 0 && laneIndex < LaneCount;
        }

        /// <summary>Eased 0..1 lane progress, falling back to linear if the curve is empty.</summary>
        public float EvaluateLaneEase(float normalisedTime)
        {
            if (LaneChangeEase == null || LaneChangeEase.length < 2)
            {
                return normalisedTime;
            }

            return LaneChangeEase.Evaluate(normalisedTime);
        }

        /// <summary>Airtime the solved arc actually produces, in seconds.</summary>
        public float SolvedAirTime =>
            TakeoffVelocity / RiseGravity + Mathf.Sqrt(2f * JumpHeight / FallGravity);

        /// <summary>
        /// Works out the jump arc.
        ///
        /// The pet must be airborne for exactly <paramref name="duration"/>, because that is
        /// the number the track validator used when it decided how much room a jumpable
        /// obstacle row needs. But the height is an art decision, and the fall should be
        /// heavier than the rise or the hop feels weightless. Those three wishes together fix
        /// gravity rather than leaving it free, so gravity is solved here instead of guessed.
        ///
        /// With rise gravity g, fall gravity m*g and take-off speed v:
        ///     time up   = 2h / v                  (average speed over the rise is v/2)
        ///     time down = 2h / (v * sqrt(m))
        ///     duration  = (2h / v) * (1 + 1 / sqrt(m))
        /// which rearranges to the take-off speed below. Gravity then follows from v and h.
        ///
        /// Pass an <paramref name="authoredGravity"/> above zero to use a hand-set gravity
        /// instead. The arc is then whatever that height and gravity produce, and matching the
        /// track becomes the caller's problem - see WarnIfSlowerThanTrack.
        /// </summary>
        public static void SolveJump(
            float height,
            float duration,
            float fallMultiplier,
            float authoredGravity,
            out float takeoffVelocity,
            out float riseGravity,
            out float fallGravity)
        {
            float safeHeight = Mathf.Max(0.05f, height);
            float safeDuration = Mathf.Max(0.05f, duration);
            float multiplier = Mathf.Max(1f, fallMultiplier);

            if (authoredGravity > 0f)
            {
                riseGravity = authoredGravity;
                takeoffVelocity = Mathf.Sqrt(2f * riseGravity * safeHeight);
            }
            else
            {
                takeoffVelocity = (2f * safeHeight / safeDuration) * (1f + 1f / Mathf.Sqrt(multiplier));
                riseGravity = takeoffVelocity * takeoffVelocity / (2f * safeHeight);
            }

            fallGravity = riseGravity * multiplier;
        }

        /// <summary>
        /// Warns when the pet is slower or narrower than the track assumed.
        ///
        /// Being quicker than the validated numbers only makes a track easier, which is safe.
        /// Being slower makes rows the validator called fair genuinely unfair - a child losing
        /// for a reason they cannot see - so it is worth a loud console warning.
        /// </summary>
        public void WarnIfSlowerThanTrack(TrackConfig trackConfig, Object context)
        {
            if (trackConfig == null)
            {
                return;
            }

            const float tolerance = 0.01f;

            if (SolvedAirTime + tolerance < trackConfig.JumpDuration)
            {
                GameLog.Warning(
                    "Jump airtime is " + SolvedAirTime.ToString("0.000") + "s but the track was " +
                    "validated for " + trackConfig.JumpDuration.ToString("0.000") + "s. Jumpable " +
                    "rows may become unclearable. Turn on Match Gravity To Jump Duration.", context);
            }

            // Pets may slide up to 10% shorter (PetStats.MinSlide); anything shorter could end
            // before the pet is clear of a long arch.
            if (SlideDuration + tolerance < trackConfig.SlideDuration * PetStats.MinSlide)
            {
                GameLog.Warning(
                    "Slide lasts " + SlideDuration.ToString("0.000") + "s but the track was " +
                    "validated for " + trackConfig.SlideDuration.ToString("0.000") + "s. Low " +
                    "arches may become unclearable.", context);
            }

            if (LaneChangeDuration > trackConfig.LaneChangeDuration + tolerance)
            {
                GameLog.Warning(
                    "Lane changes take " + LaneChangeDuration.ToString("0.000") + "s but the " +
                    "track was validated for " + trackConfig.LaneChangeDuration.ToString("0.000") +
                    "s. Rows that need a dodge may not leave enough room.", context);
            }

            if (LaneCount != trackConfig.LaneCount ||
                !Mathf.Approximately(LaneSpacing, trackConfig.LaneWidth))
            {
                GameLog.Warning(
                    "Lane layout does not match the track: " + LaneCount + " lanes at " +
                    LaneSpacing.ToString("0.00") + "m versus " + trackConfig.LaneCount +
                    " at " + trackConfig.LaneWidth.ToString("0.00") + "m.", context);
            }
        }

        /// <summary>One-line summary for the startup log.</summary>
        public string Describe()
        {
            return "Runner tuning: " + LaneCount + " lanes at " + LaneSpacing.ToString("0.00") +
                   "m, lane change " + LaneChangeDuration.ToString("0.00") + "s, jump " +
                   JumpHeight.ToString("0.00") + "m over " + SolvedAirTime.ToString("0.00") +
                   "s (rise g " + RiseGravity.ToString("0.0") + ", fall g " +
                   FallGravity.ToString("0.0") + "), slide " + SlideDuration.ToString("0.00") +
                   "s. Timings from " + (TimingsFromTrack ? "TrackConfig." : "RunnerConfig.");
        }
    }
}
