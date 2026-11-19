using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>How good a rival pet is meant to be.</summary>
    public enum AiSkillTier
    {
        Easy = 0,
        Normal = 1,
        Skilled = 2
    }

    /// <summary>
    /// One rival pet's skill, as data rather than as code.
    ///
    /// Everything here describes how well the pet plays the game, never how the game treats
    /// it: a rival runs on the same track, reads the same obstacle rows, and is held to the
    /// same rules by the same <see cref="EdgePals.Player.RunnerController"/> as the child.
    /// There is no hidden speed, no teleporting and no ignoring obstacles. A Skilled pet is
    /// faster because it sees further ahead and fluffs fewer rows, which is the only kind of
    /// difficulty a 7-year-old can learn to beat.
    ///
    /// No machine learning, and nothing random about the track itself - only about this pet's
    /// small mistakes, and those come from a seeded generator so a race replays identically.
    /// </summary>
    [CreateAssetMenu(fileName = "AI_", menuName = "EdgePals/Race/AI Profile", order = 20)]
    public sealed class AiProfile : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Shown in the HUD and the results table.")]
        [SerializeField]
        private string displayName = "Rival";

        [SerializeField]
        private AiSkillTier tier = AiSkillTier.Normal;

        [Header("Pace")]
        [Tooltip("Multiplier on the track's own speed. Keep this VERY close to 1 - the shipped " +
                 "profiles span less than one percent. A rival that is simply faster cannot be " +
                 "out-raced by playing well, and at a few percent the pace gap swamps every " +
                 "mistake either side makes and the finishing order stops changing. Skill " +
                 "belongs in the fields below.")]
        [SerializeField]
        [Range(0.90f, 1.05f)]
        private float speedMultiplier = 1.0f;

        [Header("Skill")]
        [Tooltip("Seconds ahead of an obstacle row this pet decides what to do. Higher is " +
                 "better: below about 0.5s there is not enough time to cross two lanes, so a " +
                 "weaker pet genuinely gets caught out the way a beginner does.")]
        [SerializeField]
        [Range(0.35f, 1.40f)]
        private float planAheadSeconds = 0.75f;

        [Tooltip("Chance of fluffing any one obstacle row: the pet reads it and does nothing, " +
                 "then stumbles. This is the main dial - almost the whole difficulty gap " +
                 "between the three tiers lives here rather than in speed. Never applies " +
                 "twice in a row.")]
        [SerializeField]
        [Range(0f, 0.6f)]
        private float mistakeChance = 0.2f;

        [Tooltip("Obstacle rows at the start of the race this pet never fluffs, so the opening " +
                 "of a race looks composed and the field stays together while the child settles.")]
        [SerializeField]
        [Range(0, 10)]
        private int graceRows = 3;

        [Header("Power-ups (P05)")]
        [Tooltip("Chance the pet fires its charged signature move at a hard obstacle row (one with " +
                 "at most one safe lane). Lower means it often saves the charge too long, as beginners do.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float signatureSkill = 0.7f;

        [Header("Recovery")]
        [Tooltip("Speed multiplier the instant this pet stumbles. Same idea as the player's: " +
                 "a mistake costs momentum, never a life.")]
        [SerializeField]
        [Range(0.3f, 1f)]
        private float stumbleSpeedMultiplier = 0.6f;

        [Tooltip("Seconds taken to get back to full speed after a stumble.")]
        [SerializeField]
        [Range(0.2f, 3f)]
        private float stumbleRecoverySeconds = 1.1f;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

        public AiSkillTier Tier => tier;

        public float SpeedMultiplier => speedMultiplier;

        public float PlanAheadSeconds => planAheadSeconds;

        public float MistakeChance => mistakeChance;

        public int GraceRows => graceRows;

        public float StumbleSpeedMultiplier => stumbleSpeedMultiplier;

        public float StumbleRecoverySeconds => stumbleRecoverySeconds;

        public float SignatureSkill => signatureSkill;

        /// <summary>Used by the power-up setup tool (P05).</summary>
        public void SetSignatureSkill(float skill)
        {
            signatureSkill = Mathf.Clamp01(skill);
        }

        /// <summary>Used by the setup tool when generating the three shipped profiles.</summary>
        public void SetValues(
            string newName, AiSkillTier newTier, float newSpeed, float newPlanAhead,
            float newMistakeChance, int newGraceRows)
        {
            displayName = newName;
            tier = newTier;
            speedMultiplier = newSpeed;
            planAheadSeconds = newPlanAhead;
            mistakeChance = newMistakeChance;
            graceRows = newGraceRows;
        }
    }
}
