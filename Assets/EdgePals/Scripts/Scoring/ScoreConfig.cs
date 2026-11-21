using UnityEngine;

namespace EdgePals.Scoring
{
    /// <summary>
    /// The scoring rules (00_MASTER_PLAN.md section 4), as data. Score is a "how well did you
    /// play" number for rewards and bragging; it never affects placing.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Scoring/Score Config", fileName = "ScoreConfig")]
    public sealed class ScoreConfig : ScriptableObject
    {
        [Header("Points")]
        [Tooltip("Points per metre run.")]
        [Min(0)]
        public int pointsPerMetre = 1;

        [Tooltip("Points per Paw Coin (multiplied by the combo).")]
        [Min(0)]
        public int coinPoints = 10;

        [Tooltip("Points per Star.")]
        [Min(0)]
        public int starPoints = 100;

        [Tooltip("Points per power-up bubble popped.")]
        [Min(0)]
        public int powerUpPoints = 25;

        [Header("Style (multiplied by the combo)")]
        [Tooltip("Passing an obstacle row without stumbling.")]
        [Min(0)]
        public int cleanPassPoints = 20;

        [Tooltip("A jump or slide started in the last part of its window and still clean.")]
        [Min(0)]
        public int perfectPoints = 40;

        [Tooltip("Changing lane out of a blocked lane just before the obstacle.")]
        [Min(0)]
        public int nearMissPoints = 30;

        [Tooltip("A jump or slide is 'perfect' when it starts within this last fraction of its window.")]
        [Range(0.05f, 0.5f)]
        public float perfectWindowFraction = 0.25f;

        [Tooltip("A lane change counts as a near miss within this many seconds of the obstacle.")]
        [Range(0.1f, 1f)]
        public float nearMissSeconds = 0.3f;

        [Header("Combo")]
        [Tooltip("Combo steps needed for x2, x3, x4 and x5. Each style event is one step; a stumble resets to x1.")]
        public int[] comboThresholds = { 3, 7, 12, 20 };

        [Header("Events")]
        [Tooltip("Most ScoreChanged events per racer per second (the score ticks every frame).")]
        [Range(1f, 30f)]
        public float scoreEventsPerSecond = 10f;
    }
}
