#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Session
{
    /// <summary>
    /// P16 performance run, DEVELOPMENT BUILDS ONLY. Started with <c>-perfRace</c> on the command
    /// line (Windows) or as an intent extra on Android:
    /// <code>adb shell am start -n com.edgepals.game/com.unity3d.player.UnityPlayerGameActivity -e unity "-perfRace"</code>
    /// It races one Single Race in every world (Meadow, River, Snow, Desert, Volcano) and the
    /// Grand Tour, each with the full field of 4 pets, then an Endless run of
    /// <c>-perfEndless &lt;seconds&gt;</c> (default 300) if given, going menu -> race -> results -> menu
    /// exactly as a child would, then quits. The <see cref="PerfProbe"/> writes one report row per
    /// scene visit. The child's pet runs without input (it stumbles at obstacles), which keeps
    /// all the effects busy.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PerfAutoRun : MonoBehaviour
    {
        private static readonly string[] DefaultTracks =
        {
            "meadow_01", "river_01", "snow_01", "desert_01", "volcano_01", "grand_tour_01"
        };

        private readonly Queue<string> _tracks = new Queue<string>();
        private float _endlessSeconds;
        private bool _endlessDone;
        private float _resultsTimer = -1f;
        private float _endlessTimer = -1f;

        public static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-perfRace") >= 0 || AndroidRequested();

        public static PerfAutoRun Create(Transform host)
        {
            return host.gameObject.AddComponent<PerfAutoRun>();
        }

        private void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();

            // -perfTracks meadow_01,grand_tour_01 races only those (none = every world).
            int only = Array.IndexOf(args, "-perfTracks");
            string[] tracks = only >= 0 && only + 1 < args.Length ? args[only + 1].Split(',') : DefaultTracks;
            foreach (string track in tracks)
            {
                if (track.Length > 0 && track != "none")
                {
                    _tracks.Enqueue(track);
                }
            }

            int endless = Array.IndexOf(args, "-perfEndless");
            if (endless >= 0)
            {
                _endlessSeconds = endless + 1 < args.Length && float.TryParse(args[endless + 1], out float s) ? s : 300f;
            }

            // No tutorial in the way, and the menu does not wait for taps.
            EdgePals.UI.MenuRoot.AutoStartTutorialOverride = false;
            SceneManager.sceneLoaded += HandleLoaded;
            GameLog.Info("Performance run: " + _tracks.Count + " races" + (_endlessSeconds > 0f ? ", then Endless " + _endlessSeconds + " s" : string.Empty) + ".");
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleLoaded;
        }

        private void HandleLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == SceneCatalog.MainMenu)
            {
                // A short wait, so the menu itself is measured too.
                Invoke(nameof(StartNext), 4f);
            }
            else if (scene.name == SceneCatalog.Results)
            {
                _resultsTimer = 3f;
            }
            else if (scene.name == SceneCatalog.Race01 && _endlessTimer == 0f)
            {
                _endlessTimer = _endlessSeconds;
            }
        }

        private void StartNext()
        {
            if (!ServiceLocator.TryGet(out SessionService sessions) || sessions.Catalog == null)
            {
                GameLog.Warning("Performance run: no session service; stopping.");
                Quit();
                return;
            }

            while (_tracks.Count > 0)
            {
                string id = _tracks.Dequeue();
                Data.TrackDefinition track = sessions.Catalog.Tracks != null ? sessions.Catalog.Tracks.Find(id) : null;
                if (track != null)
                {
                    GameLog.Info("Performance run: racing " + track.DisplayName + ".");
                    sessions.StartSingleRace(track, null, Data.AiSkillTier.Normal);
                    return;
                }
            }

            if (_endlessSeconds > 0f && !_endlessDone && sessions.Catalog.EndlessTrack != null)
            {
                _endlessDone = true;
                _endlessTimer = 0f;
                GameLog.Info("Performance run: Endless for " + _endlessSeconds + " s.");
                sessions.StartEndless(sessions.Catalog.EndlessTrack, null, 4242);
                return;
            }

            Quit();
        }

        private void Update()
        {
            if (_resultsTimer > 0f)
            {
                _resultsTimer -= Time.unscaledDeltaTime;
                if (_resultsTimer <= 0f && ServiceLocator.TryGet(out SessionService sessions))
                {
                    sessions.EndSession();
                }
            }

            if (_endlessTimer > 0f)
            {
                // Endless: keep the hearts topped up so the run lasts, then end it.
                var run = FindAnyObjectByType<EdgePals.Endless.EndlessRun>();
                if (run != null && run.Hearts < 3)
                {
                    run.SetHearts(3);
                }

                _endlessTimer -= Time.unscaledDeltaTime;
                if (_endlessTimer <= 0f && ServiceLocator.TryGet(out SessionService sessions))
                {
                    _endlessTimer = -1f;
                    sessions.EndSession();
                }
            }
        }

        private static void Quit()
        {
            GameLog.Info("Performance run finished. Report: " + PerfProbe.ReportPath);
            if (PerfProbe.Instance != null)
            {
                PerfProbe.Instance.Flush();
            }

            Application.Quit();
        }

        private static bool AndroidRequested()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent"))
                {
                    string extra = intent.Call<string>("getStringExtra", "unity");
                    return extra != null && extra.Contains("-perfRace");
                }
            }
            catch (Exception)
            {
                return false;
            }
#else
            return false;
#endif
        }
    }
}
#endif
