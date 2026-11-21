using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>
    /// All P12 progression data in one place, reached through the session catalog so every
    /// scene (and every test) that knows the catalog knows the rules.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Progression Config", fileName = "ProgressionConfig")]
    public sealed class ProgressionConfig : ScriptableObject
    {
        [Tooltip("Coins, stars and XP per race.")]
        [SerializeField]
        private RewardTable rewards;

        [Tooltip("What unlocks pets and cups.")]
        [SerializeField]
        private UnlockRuleSet unlocks;

        [Tooltip("Daily missions.")]
        [SerializeField]
        private MissionPool missions;

        [Tooltip("The sticker album.")]
        [SerializeField]
        private StickerAlbum album;

        [Tooltip("One fixed gift per day.")]
        [SerializeField]
        private DailyGiftTable gifts;

        [Tooltip("Pet levels and their cosmetic rewards.")]
        [SerializeField]
        private PetLevelTable petLevels;

        [Header("Daily missions")]
        [Tooltip("Paw Level: +this score multiplier each time all 3 daily missions are done.")]
        [SerializeField]
        [Range(0f, 0.5f)]
        private float pawLevelStep = 0.1f;

        [Tooltip("Highest Paw Level (multiplier = 1 + level x step, so 10 x 0.1 = x2).")]
        [SerializeField]
        [Range(0, 20)]
        private int maxPawLevel = 10;

        [Header("Golden paws")]
        [Tooltip("Golden paws hidden in every (non-Endless) track.")]
        [SerializeField]
        [Range(0, 2)]
        private int goldenPawsPerTrack = 2;

        [Header("Letter hunt (P-A-W-S)")]
        [Tooltip("Coins for collecting all four letters.")]
        [SerializeField]
        [Min(0)]
        private int letterHuntCoins = 150;

        [Tooltip("Exclusive sticker for collecting all four letters.")]
        [SerializeField]
        private string letterHuntStickerId = "letters.paws";

        public RewardTable Rewards => rewards;
        public UnlockRuleSet Unlocks => unlocks;
        public MissionPool Missions => missions;
        public StickerAlbum Album => album;
        public DailyGiftTable Gifts => gifts;
        public PetLevelTable PetLevels => petLevels;
        public float PawLevelStep => pawLevelStep;
        public int MaxPawLevel => maxPawLevel;
        public int GoldenPawsPerTrack => goldenPawsPerTrack;
        public int LetterHuntCoins => letterHuntCoins;
        public string LetterHuntStickerId => letterHuntStickerId;

        public void EditorSet(RewardTable rewardTable, UnlockRuleSet unlockRules, MissionPool pool, StickerAlbum stickerAlbum,
            DailyGiftTable giftTable, PetLevelTable levels)
        {
            rewards = rewardTable;
            unlocks = unlockRules;
            missions = pool;
            album = stickerAlbum;
            gifts = giftTable;
            petLevels = levels;
        }
    }
}
