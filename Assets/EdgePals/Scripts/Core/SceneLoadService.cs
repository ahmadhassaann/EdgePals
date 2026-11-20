using System;
using System.Collections;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Core
{
    /// <summary>
    /// Coroutine-driven implementation of <see cref="ISceneLoadService"/>.
    ///
    /// This is a MonoBehaviour because async scene loading needs a coroutine host.
    /// GameBootstrap adds it to its own persistent GameObject, so it survives scene changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneLoadService : MonoBehaviour, ISceneLoadService
    {
        /// <summary>
        /// Unity reports 0..0.9 while streaming and reserves the rest for activation.
        /// Dividing by this turns it into a believable 0..1 bar.
        /// </summary>
        private const float StreamingProgressCeiling = 0.9f;

        private Coroutine _loadRoutine;

        public bool IsLoading { get; private set; }

        public SceneId CurrentScene { get; private set; } = SceneId.Bootstrap;

        public event Action<SceneId> SceneLoadStarted;
        public event Action<float> SceneLoadProgress;
        public event Action<SceneId> SceneLoadCompleted;

        public void Initialize()
        {
            string activeSceneName = SceneManager.GetActiveScene().name;
            if (SceneCatalog.TryGetSceneId(activeSceneName, out SceneId id))
            {
                CurrentScene = id;
            }
            else
            {
                GameLog.Warning(
                    $"Active scene '{activeSceneName}' is not an EdgePals scene. " +
                    "CurrentScene defaults to Bootstrap.");
            }
        }

        public void Shutdown()
        {
            if (_loadRoutine != null)
            {
                StopCoroutine(_loadRoutine);
                _loadRoutine = null;
            }

            IsLoading = false;
            SceneLoadStarted = null;
            SceneLoadProgress = null;
            SceneLoadCompleted = null;
        }

        public bool LoadScene(SceneId id)
        {
            if (IsLoading)
            {
                GameLog.Warning($"Ignored request to load '{id}' because a load is already running.");
                return false;
            }

            if (!isActiveAndEnabled)
            {
                GameLog.Error("SceneLoadService is inactive and cannot start a load.");
                return false;
            }

            _loadRoutine = StartCoroutine(LoadRoutine(id));
            return true;
        }

        public bool ReloadCurrentScene()
        {
            return LoadScene(CurrentScene);
        }

        private IEnumerator LoadRoutine(SceneId id)
        {
            IsLoading = true;
            string sceneName = SceneCatalog.GetSceneName(id);
            GameLog.Info($"Loading scene '{sceneName}'...");
            SceneLoadStarted?.Invoke(id);
            SceneLoadProgress?.Invoke(0f);

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                // Unity returns null when the scene is missing from Build Settings.
                GameLog.Error(
                    $"Could not load scene '{sceneName}'. " +
                    "Add it to Build Settings via Tools > EdgePals > Setup > Create Scenes.");
                IsLoading = false;
                _loadRoutine = null;
                yield break;
            }

            while (!operation.isDone)
            {
                SceneLoadProgress?.Invoke(Mathf.Clamp01(operation.progress / StreamingProgressCeiling));
                yield return null;
            }

            SceneLoadProgress?.Invoke(1f);
            CurrentScene = id;
            IsLoading = false;
            _loadRoutine = null;

            GameLog.Info($"Scene '{sceneName}' loaded.");
            SceneLoadCompleted?.Invoke(id);
        }
    }
}
