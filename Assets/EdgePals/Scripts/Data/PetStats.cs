using System;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// How one pet handles. Every value is a multiplier or an override on the validated
    /// RunnerConfig/TrackConfig values, and every value is clamped to the envelope the track
    /// validator proved fair (see <see cref="Clamped"/>):
    ///
    ///   - a pet may be quicker than the validated timings, never slower;
    ///   - jump airtime never changes (gravity is solved from it), only the visual height;
    ///   - top speed never exceeds TrackConfig.MaxForwardSpeed (enforced in RunnerController).
    ///
    /// Stats only ever change feel and small edges. Module 4 measured that big pace gaps decide
    /// races on their own, so the speed spread is kept to two percent.
    /// </summary>
    [Serializable]
    public struct PetStats
    {
        public const float MinSpeed = 0.98f;
        public const float MaxSpeed = 1.02f;
        public const float MinAcceleration = 0.8f;
        public const float MaxAcceleration = 1.25f;
        public const float MinLaneChange = 0.8f;
        public const float MinSlide = 0.9f;
        public const float MinStumbleRecovery = 0.8f;
        public const float MaxStumbleRecovery = 1.25f;
        public const float MinJumpHeight = 1.2f;
        public const float MaxJumpHeight = 1.7f;
        public const float MinBuffer = 1f;
        public const float MaxBuffer = 1.6f;

        [Tooltip("Forward speed multiplier, 0.98-1.02. Capped at the track's validated top speed anyway.")]
        public float speedMultiplier;

        [Tooltip("How quickly the pet reaches full speed after GO and after a stumble. 0.8-1.25.")]
        public float acceleration;

        [Tooltip("Lane change duration multiplier. 0.8-1: never slower than the validated lane change.")]
        public float laneChangeDuration;

        [Tooltip("Slide duration multiplier. 0.9-1: never slower to recover, never too short to clear an arch.")]
        public float slideDuration;

        [Tooltip("Stumble recovery time multiplier. Below 1 recovers faster. 0.8-1.25.")]
        public float stumbleRecovery;

        [Tooltip("Jump peak height in metres (visual only - airtime is fixed by the track). 1.2-1.7.")]
        public float jumpHeight;

        [Tooltip("Jump and slide input buffer multiplier, so early swipes are remembered longer. 1-1.6.")]
        public float inputBuffer;

        [Tooltip("Radius at which coins drift to this pet, in metres. Used by power-ups in P05.")]
        public float coinMagnetRadius;

        /// <summary>A plain, perfectly average pet.</summary>
        public static PetStats Default => new PetStats
        {
            speedMultiplier = 1f,
            acceleration = 1f,
            laneChangeDuration = 1f,
            slideDuration = 1f,
            stumbleRecovery = 1f,
            jumpHeight = 1.4f,
            inputBuffer = 1f,
            coinMagnetRadius = 0f
        };

        /// <summary>
        /// The stats forced into the validated envelope. Anything that had to change is logged,
        /// naming the pet, so a bad asset is noticed rather than silently making a track unfair.
        /// </summary>
        public PetStats Clamped(string petName, UnityEngine.Object context = null)
        {
            PetStats c = this;
            c.speedMultiplier = Clamp(petName, "speed", speedMultiplier, MinSpeed, MaxSpeed, context);
            c.acceleration = Clamp(petName, "acceleration", acceleration, MinAcceleration, MaxAcceleration, context);
            c.laneChangeDuration = Clamp(petName, "lane change", laneChangeDuration, MinLaneChange, 1f, context);
            c.slideDuration = Clamp(petName, "slide", slideDuration, MinSlide, 1f, context);
            c.stumbleRecovery = Clamp(petName, "stumble recovery", stumbleRecovery, MinStumbleRecovery, MaxStumbleRecovery, context);
            c.jumpHeight = Clamp(petName, "jump height", jumpHeight, MinJumpHeight, MaxJumpHeight, context);
            c.inputBuffer = Clamp(petName, "input buffer", inputBuffer, MinBuffer, MaxBuffer, context);
            c.coinMagnetRadius = Mathf.Max(0f, coinMagnetRadius);
            return c;
        }

        private static float Clamp(string petName, string stat, float value, float min, float max, UnityEngine.Object context)
        {
            float clamped = Mathf.Clamp(value, min, max);
            if (!Mathf.Approximately(clamped, value))
            {
                GameLog.Warning("Pet '" + petName + "' " + stat + " " + value.ToString("0.###") + " is outside the fair range " +
                                min.ToString("0.##") + "-" + max.ToString("0.##") + ". Using " + clamped.ToString("0.###") + ".", context);
            }

            return clamped;
        }
    }
}
