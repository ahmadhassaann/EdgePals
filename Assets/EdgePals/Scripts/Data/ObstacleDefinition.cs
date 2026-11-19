using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// One reusable obstacle archetype: what it looks like, how much track it occupies,
    /// and - critically - how the racer is expected to get past it.
    ///
    /// <see cref="evasionAction"/> is what the track validator reasons about, so it must
    /// describe the obstacle honestly. Marking a crate as Jump would let the validator
    /// approve a track the player cannot actually finish.
    /// </summary>
    [CreateAssetMenu(fileName = "Obstacle_", menuName = "EdgePals/Track/Obstacle Definition", order = 11)]
    public sealed class ObstacleDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable id used by saves and analytics. Never rename once shipped.")]
        [SerializeField]
        private string obstacleId = "obstacle";

        [Tooltip("Friendly name shown in editor tooling.")]
        [SerializeField]
        private string displayName = "Obstacle";

        [SerializeField]
        private ObstacleKind kind = ObstacleKind.SmallBarrier;

        [Header("Rules")]
        [Tooltip("How the racer survives this obstacle without leaving its lane. " +
                 "Crates must be ChangeLane: they cannot be jumped or slid under.")]
        [SerializeField]
        private EvasionAction evasionAction = EvasionAction.Jump;

        [Tooltip("Metres of track this obstacle occupies, used for spacing checks and to " +
                 "detect collectibles buried inside it.")]
        [SerializeField]
        [Range(0.5f, 12f)]
        private float lengthAlongTrack = 1.5f;

        [Tooltip("Bottom of the blocked band, in metres. A barrier or crate blocks from the " +
                 "ground up, so this is 0. A tunnel blocks only overhead, so this is the " +
                 "height of the gap the racer slides through.")]
        [SerializeField]
        [Range(0f, 5f)]
        private float blockedLowHeight;

        [Tooltip("Top of the blocked band, in metres. Anything outside the band is reachable, " +
                 "so a star above a barrier or a coin under a tunnel is legal.")]
        [SerializeField]
        [Range(0.1f, 6f)]
        private float blockedHighHeight = 1f;

        [Header("Visual")]
        [Tooltip("Prefab spawned through the pool. Leave empty and the setup tool will " +
                 "generate a placeholder shape.")]
        [SerializeField]
        private GameObject prefab;

        public string ObstacleId => obstacleId;

        public string DisplayName => displayName;

        public ObstacleKind Kind => kind;

        public EvasionAction EvasionAction => evasionAction;

        public float LengthAlongTrack => lengthAlongTrack;

        public float BlockedLowHeight => blockedLowHeight;

        public float BlockedHighHeight => Mathf.Max(blockedHighHeight, blockedLowHeight);

        public GameObject Prefab => prefab;

        /// <summary>True when something at this height sits inside the obstacle's solid volume.</summary>
        public bool IsHeightBlocked(float height)
        {
            return height >= blockedLowHeight && height <= BlockedHighHeight;
        }

        /// <summary>
        /// True when staying in this lane is survivable by acting.
        ///
        /// Crates return false, which is what makes an all-crate row impossible. Moving
        /// obstacles also return false: the challenge is to read the drift and not be in the
        /// lane it arrives in, so the arrival lane is genuinely blocked, not jumpable.
        /// </summary>
        public bool IsPassableInLane =>
            evasionAction != EvasionAction.ChangeLane && evasionAction != EvasionAction.Timing;

#if UNITY_EDITOR
        /// <summary>
        /// Keeps the declared evasion honest for kinds whose rule is fixed by design.
        /// Runs in the editor only; it never touches a built player.
        /// </summary>
        private void OnValidate()
        {
            if (kind == ObstacleKind.Crate && evasionAction != Data.EvasionAction.ChangeLane)
            {
                evasionAction = Data.EvasionAction.ChangeLane;
                Debug.LogWarning(
                    "[EdgePals] " + name + ": a Crate must use ChangeLane. Corrected automatically.",
                    this);
            }

            if (string.IsNullOrWhiteSpace(obstacleId))
            {
                obstacleId = name;
            }
        }
#endif
    }
}
