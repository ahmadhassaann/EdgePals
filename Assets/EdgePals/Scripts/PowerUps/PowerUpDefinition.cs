using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>What a power-up does. Each one only ever helps the pet that collected it.</summary>
    public enum PowerUpEffect
    {
        /// <summary>Speed boost; the pet is obstacle-immune for the boost and its slow-down.</summary>
        Zoomies = 0,

        /// <summary>Absorbs the next stumble.</summary>
        BubbleShield = 1,

        /// <summary>Pulls this pet's coins in from every lane ahead.</summary>
        PawMagnet = 2,

        /// <summary>The next few jumps are higher and clear crates.</summary>
        SpringPaws = 3,

        /// <summary>Coins count double.</summary>
        DoubleCoins = 4
    }

    /// <summary>
    /// One power-up. Contents are always shown in the bubble (its icon), never random, and a
    /// power-up never affects any other racer.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Power-Up", fileName = "PowerUp_New")]
    public sealed class PowerUpDefinition : ScriptableObject
    {
        [Tooltip("Stable id used by events, networking and logs, e.g. 'zoomies'.")]
        [SerializeField]
        private string powerUpId = "powerup";

        [Tooltip("Localisation key for the name shown in the HUD (P09).")]
        [SerializeField]
        private string nameKey = "powerup.name";

        [Tooltip("Name used until localisation exists.")]
        [SerializeField]
        private string displayName = "Power-up";

        [Tooltip("What it does.")]
        [SerializeField]
        private PowerUpEffect effect;

        [Tooltip("Seconds it lasts, in race time. Bubble Shield: the longest it waits to be used.")]
        [SerializeField]
        [Min(0f)]
        private float duration = 6f;

        [Tooltip("Zoomies: speed multiplier. Paw Magnet: radius in metres. Spring Paws: number of jumps. " +
                 "Double Coins: coin multiplier.")]
        [SerializeField]
        [Min(0f)]
        private float magnitude = 1f;

        [Tooltip("Zoomies only: seconds of shielded slow-down after the boost, while speed eases back.")]
        [SerializeField]
        [Min(0f)]
        private float settleSeconds = 1f;

        [Tooltip("Colour of the bubble and HUD icon.")]
        [SerializeField]
        private Color color = Color.white;

        [Tooltip("The little 3D icon floating inside the bubble.")]
        [SerializeField]
        private Mesh iconMesh;

        [Tooltip("Material for the icon.")]
        [SerializeField]
        private Material iconMaterial;

        [Tooltip("HUD icon (P09).")]
        [SerializeField]
        private Sprite icon;

        [Tooltip("Optional sound on pickup (P13).")]
        [SerializeField]
        private AudioClip pickupSound;

        public string PowerUpId => powerUpId;
        public string NameKey => nameKey;
        public string DisplayName => displayName;
        public PowerUpEffect Effect => effect;
        public float Duration => duration;
        public float Magnitude => magnitude;
        public float SettleSeconds => settleSeconds;
        public Color Color => color;
        public Mesh IconMesh => iconMesh;
        public Material IconMaterial => iconMaterial;
        public Sprite Icon => icon;
        public AudioClip PickupSound => pickupSound;

        /// <summary>True for power-ups that run on a timer (all but the shield). Only one timed power-up is active at once.</summary>
        public bool IsTimed => effect != PowerUpEffect.BubbleShield;

#if UNITY_EDITOR
        public void EditorSetup(string id, string name, PowerUpEffect kind, float seconds, float amount, float settle,
            Color tint, Mesh mesh, Material material)
        {
            powerUpId = id;
            nameKey = "powerup." + id + ".name";
            displayName = name;
            effect = kind;
            duration = seconds;
            magnitude = amount;
            settleSeconds = settle;
            color = tint;
            iconMesh = mesh;
            iconMaterial = material;
        }
#endif
    }
}
