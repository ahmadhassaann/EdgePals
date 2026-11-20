using System;
using UnityEngine;

namespace EdgePals.Edge.Simulation
{
    /// <summary>The cost and urgency of one task type.</summary>
    [Serializable]
    public struct EdgeTaskTypeSettings
    {
        [Tooltip("Payload uploaded with the task, bytes.")]
        [Min(1)] public int payloadBytes;

        [Tooltip("Processing cost at the reference speed (1.0), milliseconds.")]
        [Min(0f)] public float computeMs;

        [Tooltip("The task is useful only if answered within this many milliseconds.")]
        [Min(1f)] public float deadlineMs;

        [Tooltip("At most one task of this type per racer every this many milliseconds (0 = every event).")]
        [Min(0f)] public float minIntervalMs;
    }

    /// <summary>
    /// SIMULATED task costs per type (P14): payload, compute, deadline and rate limit. Position
    /// updates are limited by <see cref="positionUpdateHz"/>. Defaults are documented in
    /// DEVELOPMENT.md; they are assumptions for the experiment, not measurements.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Edge/Task Settings", fileName = "EdgeTaskSettings")]
    public sealed class EdgeTaskSettings : ScriptableObject
    {
        [Tooltip("Position updates per racer per second (the game samples at 10 Hz).")]
        [Range(1f, 10f)]
        public float positionUpdateHz = 10f;

        [Tooltip("Settings per task type, indexed by EdgeTaskType.")]
        public EdgeTaskTypeSettings[] types = Defaults();

        public EdgeTaskTypeSettings For(EdgeTaskType type)
        {
            int i = (int)type;
            return types != null && i < types.Length ? types[i] : Defaults()[i];
        }

        public static EdgeTaskTypeSettings[] Defaults()
        {
            return new[]
            {
                new EdgeTaskTypeSettings { payloadBytes = 64, computeMs = 2f, deadlineMs = 100f },    // PositionUpdate
                new EdgeTaskTypeSettings { payloadBytes = 96, computeMs = 4f, deadlineMs = 80f },     // ActionEvent
                new EdgeTaskTypeSettings { payloadBytes = 256, computeMs = 12f, deadlineMs = 120f },  // CollisionValidation
                new EdgeTaskTypeSettings { payloadBytes = 512, computeMs = 8f, deadlineMs = 200f },   // CheckpointSync
                new EdgeTaskTypeSettings { payloadBytes = 128, computeMs = 6f, deadlineMs = 150f },   // PowerUpEvent
                new EdgeTaskTypeSettings { payloadBytes = 1024, computeMs = 10f, deadlineMs = 250f, minIntervalMs = 100f }, // RaceStateUpdate
                new EdgeTaskTypeSettings { payloadBytes = 2048, computeMs = 20f, deadlineMs = 500f }  // FinishSync
            };
        }
    }
}
