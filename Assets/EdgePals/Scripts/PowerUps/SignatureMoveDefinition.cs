using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>What a pet's signature move does.</summary>
    public enum SignatureEffect
    {
        /// <summary>Biscuit: a bubble shield plus a small burst of coins.</summary>
        HappyBark = 0,

        /// <summary>Luna: an instant lane hop with a moment of obstacle immunity.</summary>
        CatDash = 1,

        /// <summary>Clover: the next jump is higher and clears crates.</summary>
        SuperHop = 2,

        /// <summary>Pepper: a short burst of Zoomies.</summary>
        MiniZoomies = 3
    }

    /// <summary>
    /// A pet's signature move: charged by collecting Paw Coins, fired from the big HUD button,
    /// a double tap or the E key. Same fairness rules as power-ups: it only helps its own pet.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Signature Move", fileName = "Signature_New")]
    public sealed class SignatureMoveDefinition : ScriptableObject
    {
        [Tooltip("Must match PetDefinition.SignatureMoveId, e.g. 'happy_bark'.")]
        [SerializeField]
        private string moveId = "move";

        [Tooltip("Localisation key for the move's name (P09).")]
        [SerializeField]
        private string nameKey = "signature.name";

        [Tooltip("Name used until localisation exists.")]
        [SerializeField]
        private string displayName = "Move";

        [Tooltip("What it does.")]
        [SerializeField]
        private SignatureEffect effect;

        [Tooltip("Paw Coins needed to charge it. Also the main balance knob between pets.")]
        [SerializeField]
        [Range(5, 100)]
        private int chargeCoins = 25;

        [Tooltip("Happy Bark: coins in the burst. Cat Dash: lane hop seconds. Mini Zoomies: boost seconds. Super Hop: jumps.")]
        [SerializeField]
        [Min(0f)]
        private float magnitude = 1f;

        [Tooltip("Cat Dash: seconds of obstacle immunity.")]
        [SerializeField]
        [Min(0f)]
        private float immunitySeconds;

        [Tooltip("HUD button icon (P09).")]
        [SerializeField]
        private Sprite icon;

        public string MoveId => moveId;
        public string NameKey => nameKey;
        public string DisplayName => displayName;
        public SignatureEffect Effect => effect;
        public int ChargeCoins => chargeCoins;
        public float Magnitude => magnitude;
        public float ImmunitySeconds => immunitySeconds;
        public Sprite Icon => icon;

#if UNITY_EDITOR
        public void EditorSetup(string id, string name, SignatureEffect kind, int coins, float amount, float immunity)
        {
            moveId = id;
            nameKey = "signature." + id + ".name";
            displayName = name;
            effect = kind;
            chargeCoins = coins;
            magnitude = amount;
            immunitySeconds = immunity;
        }
#endif
    }
}
