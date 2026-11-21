using UnityEngine;

namespace EdgePals.Session
{
    /// <summary>The three ways to play (00_MASTER_PLAN.md section 3).</summary>
    public enum GameModeType
    {
        /// <summary>Grand Prix cup: three rounds in different worlds, points carry over.</summary>
        Cup = 0,

        /// <summary>One quick race on any unlocked track.</summary>
        SingleRace = 1,

        /// <summary>Solo run with no finish line, three hearts, worlds rotating.</summary>
        Endless = 2
    }

    /// <summary>A game mode as menus show it (P10): name, icon, short description key.</summary>
    [CreateAssetMenu(menuName = "EdgePals/Session/Game Mode", fileName = "Mode_New")]
    public sealed class GameModeDefinition : ScriptableObject
    {
        [Tooltip("Which mode this is.")]
        [SerializeField]
        private GameModeType mode;

        [Tooltip("Localisation key for the mode's name (P10).")]
        [SerializeField]
        private string nameKey = "mode.name";

        [Tooltip("Name used until localisation exists.")]
        [SerializeField]
        private string displayName = "Mode";

        [Tooltip("Localisation key for a one-line description.")]
        [SerializeField]
        private string descriptionKey = "mode.description";

        [Tooltip("Menu icon (P10).")]
        [SerializeField]
        private Sprite icon;

        public GameModeType Mode => mode;
        public string NameKey => nameKey;
        public string DisplayName => displayName;
        public string DescriptionKey => descriptionKey;
        public Sprite Icon => icon;

#if UNITY_EDITOR
        public void EditorSetup(GameModeType type, string id, string name)
        {
            mode = type;
            nameKey = "mode." + id + ".name";
            descriptionKey = "mode." + id + ".description";
            displayName = name;
        }
#endif
    }
}
