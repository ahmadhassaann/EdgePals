using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>What a daily mission counts. Progress adds up over the day's races.</summary>
    public enum MissionKind
    {
        Jumps = 0,
        Slides = 1,
        CollectCoins = 2,
        UsePowerUps = 3,
        FinishTopTwo = 4,
        PerfectActions = 5,
        CupRoundInWorld = 6,
        CollectStars = 7,
        NearMisses = 8,
        FinishRaces = 9
    }

    /// <summary>
    /// One kind of daily mission (P12): "Jump 20 times", "Finish 2nd or better"... Three are
    /// picked per day from the pool, the same three for everyone on that date.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Mission", fileName = "Mission_New")]
    public sealed class MissionDefinition : ScriptableObject
    {
        [Tooltip("Stable id (saved).")]
        [SerializeField]
        private string missionId = "mission";

        [Tooltip("What is counted.")]
        [SerializeField]
        private MissionKind kind;

        [Tooltip("How many to reach.")]
        [SerializeField]
        [Min(1)]
        private int target = 10;

        [Tooltip("World id for 'play a cup round in world X' (e.g. 'river'). Empty for other kinds.")]
        [SerializeField]
        private string worldId = string.Empty;

        [Tooltip("Localization key of the text, with {0} for the target (e.g. 'Jump {0} times').")]
        [SerializeField]
        private string textKey = "mission.jumps";

        [Tooltip("Coins given when done.")]
        [SerializeField]
        [Min(0)]
        private int rewardCoins = 20;

        [Tooltip("Sticker given when done (empty for none).")]
        [SerializeField]
        private string rewardStickerId = string.Empty;

        public string MissionId => missionId;
        public MissionKind Kind => kind;
        public int Target => target;
        public string WorldId => worldId;
        public string TextKey => textKey;
        public int RewardCoins => rewardCoins;
        public string RewardStickerId => rewardStickerId;

        public void EditorSetup(string id, MissionKind missionKind, int amount, string key, int coins, string sticker, string world = "")
        {
            missionId = id;
            kind = missionKind;
            target = Mathf.Max(1, amount);
            textKey = key;
            rewardCoins = coins;
            rewardStickerId = sticker ?? string.Empty;
            worldId = world ?? string.Empty;
        }
    }
}
