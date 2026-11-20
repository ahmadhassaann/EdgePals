namespace EdgePals.Core
{
    /// <summary>
    /// Every scene shipped by EdgePals.
    /// The numeric values intentionally match the Build Settings order created by
    /// Tools > EdgePals > Setup, but code should always load scenes by name through
    /// <see cref="SceneCatalog"/> rather than by build index.
    /// </summary>
    public enum SceneId
    {
        Bootstrap = 0,
        MainMenu = 1,
        PetSelection = 2,
        Race01 = 3,
        Results = 4
    }

    /// <summary>
    /// Maps <see cref="SceneId"/> values to scene asset names.
    /// Keeping the strings here means no magic scene names are scattered through gameplay code.
    /// </summary>
    public static class SceneCatalog
    {
        public const string Bootstrap = "Bootstrap";
        public const string MainMenu = "MainMenu";
        public const string PetSelection = "PetSelection";
        public const string Race01 = "Race01";
        public const string Results = "Results";

        /// <summary>Scene order used when building the Build Settings list.</summary>
        public static readonly SceneId[] BuildOrder =
        {
            SceneId.Bootstrap,
            SceneId.MainMenu,
            SceneId.PetSelection,
            SceneId.Race01,
            SceneId.Results
        };

        public static string GetSceneName(SceneId id)
        {
            switch (id)
            {
                case SceneId.Bootstrap: return Bootstrap;
                case SceneId.MainMenu: return MainMenu;
                case SceneId.PetSelection: return PetSelection;
                case SceneId.Race01: return Race01;
                case SceneId.Results: return Results;
                default: return MainMenu;
            }
        }

        /// <summary>Resolves a loaded scene's name back to a <see cref="SceneId"/>.</summary>
        public static bool TryGetSceneId(string sceneName, out SceneId id)
        {
            switch (sceneName)
            {
                case Bootstrap: id = SceneId.Bootstrap; return true;
                case MainMenu: id = SceneId.MainMenu; return true;
                case PetSelection: id = SceneId.PetSelection; return true;
                case Race01: id = SceneId.Race01; return true;
                case Results: id = SceneId.Results; return true;
                default: id = SceneId.MainMenu; return false;
            }
        }
    }
}
