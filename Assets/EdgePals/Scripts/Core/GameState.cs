namespace EdgePals.Core
{
    /// <summary>
    /// High-level state of the application.
    ///
    /// This describes *what the player is doing*, not which scene is loaded.
    /// Scene loading is handled separately by <see cref="ISceneLoadService"/>.
    /// </summary>
    public enum GameState
    {
        /// <summary>Services are still initialising in the Bootstrap scene.</summary>
        Booting = 0,

        MainMenu = 1,

        PetSelection = 2,

        /// <summary>A scene transition is in progress.</summary>
        Loading = 3,

        /// <summary>An active race is running.</summary>
        Racing = 4,

        /// <summary>Race is running but suspended by the pause menu.</summary>
        Paused = 5,

        /// <summary>Race finished, showing rewards.</summary>
        Results = 6
    }
}
