using System;

namespace EdgePals.Core
{
    /// <summary>
    /// Single entry point for scene transitions.
    /// UI and gameplay code must go through this instead of calling SceneManager directly,
    /// so loading screens and state changes stay in one place.
    /// </summary>
    public interface ISceneLoadService : IGameService
    {
        bool IsLoading { get; }

        /// <summary>The scene that finished loading most recently.</summary>
        SceneId CurrentScene { get; }

        event Action<SceneId> SceneLoadStarted;

        /// <summary>Normalised 0..1 progress, suitable for a loading bar.</summary>
        event Action<float> SceneLoadProgress;

        event Action<SceneId> SceneLoadCompleted;

        /// <summary>
        /// Starts an async single-mode load.
        /// Returns false if a load is already running or the request is invalid.
        /// </summary>
        bool LoadScene(SceneId id);

        /// <summary>Reloads <see cref="CurrentScene"/>, e.g. for a "Retry" button.</summary>
        bool ReloadCurrentScene();
    }
}
