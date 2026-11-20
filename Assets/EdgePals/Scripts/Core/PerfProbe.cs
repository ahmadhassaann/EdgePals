#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using EdgePals.Utilities;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Core
{
    /// <summary>
    /// P16 performance report, DEVELOPMENT BUILDS AND THE EDITOR ONLY (compiled out of release
    /// builds). For every scene visit it records frame rate (average, worst 1-second window, 1%
    /// low), the longest frame and hitches over 50 ms, batches, set-pass calls, triangles, memory
    /// (system used, total used, GC allocated per frame) and the scene's load time, plus the
    /// cold start time to the first menu.
    ///
    /// One line per visit goes to the log ("[EdgePals perf] ...", readable with
    /// <c>adb logcat -s Unity</c>) and one row to <c>perf_report.csv</c> in
    /// Application.persistentDataPath (pull it with <c>adb pull</c>, see DEVELOPMENT.md).
    /// Started by the bootstrap in development builds, or with <c>-perfProbe</c> in the editor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PerfProbe : MonoBehaviour
    {
        public const string FileName = "perf_report.csv";
        private const int MaxFrames = 36000;
        private const float HitchSeconds = 0.05f;
        private const int HitchLogSize = 8;

        private readonly float[] _frames = new float[MaxFrames];
        private readonly float[] _hitchAt = new float[HitchLogSize];
        private readonly float[] _hitchMs = new float[HitchLogSize];
        private int _count;
        private float _second;
        private int _secondFrames;
        private float _worstSecondFps = float.MaxValue;
        private float _maxFrame;
        private float _maxFrameAt;
        private float _firstFramesMax;
        private float _playMax;
        private float _visitTime;
        private int _hitches;
        private long _batchesTotal;
        private long _setPassTotal;
        private long _trianglesTotal;
        private long _gcTotal;
        private long _peakSystemMemory;
        private int _samples;
        private string _scene = string.Empty;
        private float _loadStarted = -1f;
        private float _loadMs;
        private bool _coldStartLogged;

        private ProfilerRecorder _batches;
        private ProfilerRecorder _setPass;
        private ProfilerRecorder _triangles;
        private ProfilerRecorder _systemMemory;
        private ProfilerRecorder _totalMemory;
        private ProfilerRecorder _gc;

        public static PerfProbe Instance { get; private set; }

        public static string ReportPath => Path.Combine(Application.persistentDataPath, FileName);

        public static PerfProbe Create(Transform host)
        {
            return Instance != null ? Instance : host.gameObject.AddComponent<PerfProbe>();
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _systemMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            _totalMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            SceneManager.sceneLoaded += HandleLoaded;
            if (ServiceLocator.TryGet(out ISceneLoadService loader))
            {
                loader.SceneLoadStarted += HandleLoadStarted;
            }

            _scene = SceneManager.GetActiveScene().name;
        }

        private void OnDisable()
        {
            Flush();
            SceneManager.sceneLoaded -= HandleLoaded;
            if (ServiceLocator.TryGet(out ISceneLoadService loader))
            {
                loader.SceneLoadStarted -= HandleLoadStarted;
            }

            _batches.Dispose();
            _setPass.Dispose();
            _triangles.Dispose();
            _systemMemory.Dispose();
            _totalMemory.Dispose();
            _gc.Dispose();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Flush();
            }
        }

        private void HandleLoadStarted(SceneId id)
        {
            Flush();
            _loadStarted = Time.realtimeSinceStartup;
        }

        private void HandleLoaded(Scene scene, LoadSceneMode mode)
        {
            Flush();
            _scene = scene.name;
            _loadMs = _loadStarted >= 0f ? (Time.realtimeSinceStartup - _loadStarted) * 1000f : 0f;
            _loadStarted = -1f;

            if (!_coldStartLogged && scene.name == SceneCatalog.MainMenu)
            {
                _coldStartLogged = true;
                Write("cold_start", "seconds=" + Time.realtimeSinceStartup.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_count < MaxFrames)
            {
                _frames[_count] = dt;
            }

            _count++;
            _visitTime += dt;
            if (dt > _maxFrame)
            {
                _maxFrame = dt;
                _maxFrameAt = _visitTime;
            }

            if (_count <= 3)
            {
                _firstFramesMax = Mathf.Max(_firstFramesMax, dt);
            }
            else
            {
                _playMax = Mathf.Max(_playMax, dt);
            }

            if (dt > HitchSeconds && _count > 3)
            {
                // The first few hitches of a visit are kept with their time, so a cause can be found.
                if (_hitches < HitchLogSize)
                {
                    _hitchAt[_hitches] = _visitTime;
                    _hitchMs[_hitches] = dt * 1000f;
                }

                _hitches++;
            }

            _second += dt;
            _secondFrames++;
            if (_second >= 1f)
            {
                _worstSecondFps = Mathf.Min(_worstSecondFps, _secondFrames / _second);
                _second = 0f;
                _secondFrames = 0;
            }

            if (_batches.Valid)
            {
                _batchesTotal += _batches.LastValue;
                _setPassTotal += _setPass.LastValue;
                _trianglesTotal += _triangles.LastValue;
                _gcTotal += _gc.LastValue;
                _peakSystemMemory = Math.Max(_peakSystemMemory, _systemMemory.LastValue);
                _samples++;
            }
        }

        /// <summary>Writes the current scene visit (if long enough to mean anything) and starts a new one.</summary>
        public void Flush()
        {
            int frames = Mathf.Min(_count, MaxFrames);
            if (frames >= 30)
            {
                float total = 0f;
                for (int i = 0; i < frames; i++)
                {
                    total += _frames[i];
                }

                Array.Sort(_frames, 0, frames);
                float onePercentLow = _frames[Mathf.Clamp(frames - 1 - frames / 100, 0, frames - 1)];
                float avgFps = frames / Mathf.Max(0.001f, total);
                int n = Mathf.Max(1, _samples);
                var row = new StringBuilder();
                var c = CultureInfo.InvariantCulture;
                row.Append("tier=").Append(DeviceTierService.TierFromActiveQualityLevel())
                   .Append(" renderScale=").Append(FrameRateGuard.CurrentRenderScale.ToString("0.00", c))
                   .Append(" seconds=").Append(total.ToString("0.0", c))
                   .Append(" fpsAvg=").Append(avgFps.ToString("0.0", c))
                   .Append(" fpsWorstSecond=").Append((_worstSecondFps == float.MaxValue ? avgFps : _worstSecondFps).ToString("0.0", c))
                   .Append(" onePercentLowMs=").Append((onePercentLow * 1000f).ToString("0.0", c))
                   .Append(" maxFrameMs=").Append((_maxFrame * 1000f).ToString("0.0", c))
                   .Append(" maxFrameAtS=").Append(_maxFrameAt.ToString("0.0", c))
                   .Append(" hitchesOver50ms=").Append(_hitches)
                   .Append(" batches=").Append(_batchesTotal / n)
                   .Append(" setPass=").Append(_setPassTotal / n)
                   .Append(" tris=").Append(_trianglesTotal / n)
                   .Append(" gcBytesPerFrame=").Append(_gcTotal / n)
                   .Append(" systemMemoryMB=").Append((_peakSystemMemory / 1048576f).ToString("0", c))
                   .Append(" totalUsedMB=").Append((_totalMemory.LastValue / 1048576f).ToString("0", c))
                   .Append(" loadMs=").Append(_loadMs.ToString("0", c))
                   .Append(" guardDowngrades=").Append(FrameRateGuard.Instance != null ? FrameRateGuard.Instance.Downgrades : 0);
                if (_hitches > 0)
                {
                    // e.g. "hitchList=12.4s:71ms|80.2s:55ms" (seconds into the visit : frame length)
                    row.Append(" hitchList=");
                    for (int i = 0; i < Mathf.Min(_hitches, HitchLogSize); i++)
                    {
                        row.Append(i > 0 ? "|" : string.Empty)
                           .Append(_hitchAt[i].ToString("0.0", c)).Append("s:")
                           .Append(_hitchMs[i].ToString("0", c)).Append("ms");
                    }
                }

                // The frames right after a scene loads are hidden by the loading overlay; reported separately.
                row.Append(" firstFramesMaxMs=").Append((_firstFramesMax * 1000f).ToString("0", c))
                   .Append(" playMaxFrameMs=").Append((_playMax * 1000f).ToString("0.0", c));
                Write(_scene, row.ToString());
            }

            _count = 0;
            _second = 0f;
            _secondFrames = 0;
            _worstSecondFps = float.MaxValue;
            _maxFrame = 0f;
            _maxFrameAt = 0f;
            _firstFramesMax = 0f;
            _playMax = 0f;
            _visitTime = 0f;
            _hitches = 0;
            _batchesTotal = 0;
            _setPassTotal = 0;
            _trianglesTotal = 0;
            _gcTotal = 0;
            _peakSystemMemory = 0;
            _samples = 0;
            _loadMs = 0f;
        }

        private static void Write(string scene, string fields)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " scene=" + scene + " " + fields;
            GameLog.Info("[EdgePals perf] " + line);
            try
            {
                File.AppendAllText(ReportPath, line + Environment.NewLine);
            }
            catch (Exception exception)
            {
                GameLog.Warning("Perf report could not be written: " + exception.Message);
            }
        }
    }
}
#endif
