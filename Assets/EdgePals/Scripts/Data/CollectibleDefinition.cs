using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>
    /// One collectible archetype: paw coin, star, or anything added later.
    /// Holds the reward value plus the idle animation and feedback hooks, so designers
    /// can retune the feel without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "Collectible_", menuName = "EdgePals/Track/Collectible Definition", order = 12)]
    public sealed class CollectibleDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable id used by saves and analytics. Never rename once shipped.")]
        [SerializeField]
        private string collectibleId = "collectible";

        [SerializeField]
        private CollectibleKind kind = CollectibleKind.PawCoin;

        [Header("Reward")]
        [Tooltip("Paw coins awarded. Stars normally award 0 coins and 1 star.")]
        [SerializeField]
        [Min(0)]
        private int coinValue = 1;

        [Tooltip("Stars awarded.")]
        [SerializeField]
        [Min(0)]
        private int starValue;

        [Header("Idle animation")]
        [Tooltip("Degrees per second of spin. Animated by a single shared driver rather " +
                 "than one Update per collectible, which matters on low-end phones.")]
        [SerializeField]
        [Range(0f, 360f)]
        private float spinDegreesPerSecond = 90f;

        [Tooltip("Vertical bob height in metres.")]
        [SerializeField]
        [Range(0f, 0.6f)]
        private float bobAmplitude = 0.15f;

        [Tooltip("Bob cycles per second.")]
        [SerializeField]
        [Range(0f, 4f)]
        private float bobFrequency = 1.1f;

        [Header("Feedback hooks")]
        [Tooltip("Prefab spawned at the pickup point. Leave empty for no VFX.")]
        [SerializeField]
        private GameObject collectVfxPrefab;

        [Tooltip("Sound played on pickup. Routed through the audio system in a later module.")]
        [SerializeField]
        private AudioClip collectSfx;

        [Header("Visual")]
        [Tooltip("Prefab spawned through the pool. Leave empty and the setup tool will " +
                 "generate a placeholder shape.")]
        [SerializeField]
        private GameObject prefab;

        [Tooltip("Default height above the track surface. Stars sit higher so they can be " +
                 "placed above a barrier as a reward for jumping.")]
        [SerializeField]
        [Range(0f, 3f)]
        private float defaultHeight = 0.8f;

        public string CollectibleId => collectibleId;

        public CollectibleKind Kind => kind;

        public int CoinValue => coinValue;

        public int StarValue => starValue;

        public float SpinDegreesPerSecond => spinDegreesPerSecond;

        public float BobAmplitude => bobAmplitude;

        public float BobFrequency => bobFrequency;

        public GameObject CollectVfxPrefab => collectVfxPrefab;

        public AudioClip CollectSfx => collectSfx;

        public GameObject Prefab => prefab;

        public float DefaultHeight => defaultHeight;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(collectibleId))
            {
                collectibleId = name;
            }
        }
#endif
    }
}
