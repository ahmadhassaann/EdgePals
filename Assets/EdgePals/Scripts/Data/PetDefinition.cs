using UnityEngine;

namespace EdgePals.Data
{
    public enum PetSpecies
    {
        Puppy = 0,
        Cat = 1,
        Bunny = 2
    }

    /// <summary>A pet's celebration when it wins (also used on podiums and menus).</summary>
    public enum PetDance
    {
        Spin = 0,
        TailSwirl = 1,
        BunnyHops = 2,
        Wiggle = 3,

        /// <summary>P10 wardrobe dance: one big jump with a spin.</summary>
        HappyJump = 4,

        /// <summary>P10 wardrobe dance: a side-to-side shimmy.</summary>
        Shimmy = 5
    }

    /// <summary>How a pet is unlocked (P10). Always by playing - never sold.</summary>
    public enum PetUnlockRule
    {
        /// <summary>Owned from the start.</summary>
        Free = 0,

        /// <summary>Finish this many races (any mode).</summary>
        FinishRaces = 1,

        /// <summary>Collect this many stars in total.</summary>
        CollectStars = 2,

        /// <summary>Earn this many Grand Prix trophies (bronze or better).</summary>
        WinCupTrophies = 3
    }

    /// <summary>
    /// Everything that makes a pet that pet: identity, look, handling and personality.
    /// The prefabs are generated from these by Tools > EdgePals > Pets > Build Pet Prefabs.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Pet Definition", fileName = "Pet_New")]
    public sealed class PetDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable id used by saves, networking and logs, e.g. 'biscuit'. Never rename a shipped id.")]
        [SerializeField]
        private string petId = "pet";

        [Tooltip("Localisation key for the pet's name, e.g. 'pet.biscuit.name'.")]
        [SerializeField]
        private string nameKey = "pet.name";

        [Tooltip("Name used until localisation exists (P10).")]
        [SerializeField]
        private string displayName = "Pet";

        [Tooltip("Kind of animal. Decides ears, tail and dance style.")]
        [SerializeField]
        private PetSpecies species;

        [Header("Prefabs")]
        [Tooltip("The pet driven by the player's swipes and keys.")]
        [SerializeField]
        private GameObject playerPrefab;

        [Tooltip("The same pet driven by AiRunnerInput, used as a rival.")]
        [SerializeField]
        private GameObject rivalPrefab;

        [Tooltip("The pet without any racing parts, for menus and the podium (P10).")]
        [SerializeField]
        private GameObject displayPrefab;
        [Tooltip("Menu icon (P10).")]
        [SerializeField]
        private Sprite icon;

        [Header("Look")]
        [Tooltip("Main fur colour.")]
        [SerializeField]
        private Color primaryColor = new Color(0.86f, 0.55f, 0.30f);

        [Tooltip("Chest, cheeks, muzzle and paws.")]
        [SerializeField]
        private Color secondaryColor = new Color(1f, 0.96f, 0.88f);

        [Tooltip("Spots, inner ears and collar.")]
        [SerializeField]
        private Color accentColor = new Color(1f, 0.55f, 0.5f);

        [Header("Handling")]
        [Tooltip("Clamped to the validated envelope when the race starts.")]
        [SerializeField]
        private PetStats stats = PetStats.Default;

        [Tooltip("Signature move id, used by P05.")]
        [SerializeField]
        private string signatureMoveId = string.Empty;

        [Header("Unlock")]
        [Tooltip("How the player earns this pet. Free for the mascot; milestones for the others (GAME_DESIGN section 10).")]
        [SerializeField]
        private PetUnlockRule unlockRule = PetUnlockRule.Free;
        [Tooltip("The milestone amount for the unlock rule (races, stars or trophies).")]
        [SerializeField]
        [Min(0)]
        private int unlockAmount;
        [Tooltip("Localisation key for the signature move's one-line description.")]
        [SerializeField]
        private string signatureDescriptionKey = string.Empty;
        [Header("Personality")]
        [Tooltip("Victory dance.")]
        [SerializeField]
        private PetDance dance;

        [Tooltip("Idle animation set id for menus (P10).")]
        [SerializeField]
        private string idleSetId = "default";

        [Tooltip("Voice set id for barks, meows and squeaks (P13).")]
        [SerializeField]
        private string voiceSetId = string.Empty;

        public string PetId => petId;
        public string NameKey => nameKey;
        public string DisplayName => displayName;
        public PetSpecies Species => species;
        public GameObject PlayerPrefab => playerPrefab;
        public GameObject RivalPrefab => rivalPrefab;
        public GameObject DisplayPrefab => displayPrefab;
        public Sprite Icon => icon;
        public Color PrimaryColor => primaryColor;
        public Color SecondaryColor => secondaryColor;
        public Color AccentColor => accentColor;
        public PetStats Stats => stats;
        public string SignatureMoveId => signatureMoveId;
        public PetDance Dance => dance;
        public string IdleSetId => idleSetId;
        public string VoiceSetId => voiceSetId;
        public PetUnlockRule UnlockRule => unlockRule;
        public int UnlockAmount => unlockAmount;
        public string SignatureDescriptionKey => signatureDescriptionKey;

#if UNITY_EDITOR
        /// <summary>Used by the pet builder to fill in a generated definition.</summary>
        public void EditorSetup(string id, string name, PetSpecies kind, Color primary, Color secondary, Color accent,
            PetStats handling, string signature, PetDance victoryDance, string voice)
        {
            petId = id;
            nameKey = "pet." + id + ".name";
            displayName = name;
            species = kind;
            primaryColor = primary;
            secondaryColor = secondary;
            accentColor = accent;
            stats = handling;
            signatureMoveId = signature;
            dance = victoryDance;
            voiceSetId = voice;
        }

        public void EditorSetUnlock(PetUnlockRule rule, int amount, string signatureDescription)
        {
            unlockRule = rule;
            unlockAmount = amount;
            signatureDescriptionKey = signatureDescription;
        }
        public void EditorSetPrefabs(GameObject player, GameObject rival, GameObject display)
        {
            displayPrefab = display;
            playerPrefab = player;
            rivalPrefab = rival;
        }
#endif
    }
}
