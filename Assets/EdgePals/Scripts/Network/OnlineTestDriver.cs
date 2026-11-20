#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EdgePals.Core;
using EdgePals.Race;
using EdgePals.Session;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Network
{
    /// <summary>
    /// TEST ONLY (editor and development builds; never in a release build). Lets an automated
    /// test drive a second copy of the game as an online client:
    ///
    ///   EdgePals.exe -batchmode -nographics -epAutoTest join -epCode SUNNY-CAT-42
    ///                -epResult result.txt [-epDelay 100 -epDrop 3] [-epRounds 3]
    ///
    /// It joins the room in local mode, ticks Ready, lets its pet auto-run, and writes what it
    /// saw to the result file: each official result (slot order and cup points), how smoothly
    /// the other pets moved, how quickly its own pet responded after GO, and GC per frame.
    /// The editor test (the host) compares that file with its own view.
    /// </summary>
    public sealed class OnlineTestDriver : MonoBehaviour
    {
        private string _resultPath;
        private RoomCode _code;
        private int _delay;
        private int _drop;
        private int _rounds = 1;
        private float _joinAt;
        private bool _joined;
        private bool _offline;
        private float _readySentAt = -10f;
        private int _resultsWritten;
        private RaceManager _manager;
        private readonly float[] _lastDistance = new float[4];
        private readonly bool[] _hasLast = new bool[4];
        private float _maxJump;
        private int _teleports;
        private int _racingFrames;
        private long _gcRacing;
        private int _gcFrames;
        private int _framesToLocalMove = -1;
        private int _framesSinceGo;
        private float _goDistance;
        private ProfilerRecorder _gc;
        private int _logs;
        private int _seenLogs;
        private long _gcLobby;
        private int _lobbyFrames;
        private long _gcCountdown;
        private int _countdownFrames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-epAutoTest") < 0)
            {
                return;
            }

            var go = new GameObject("[OnlineTestDriver]");
            DontDestroyOnLoad(go);
            go.AddComponent<OnlineTestDriver>().Read(args);
        }

        private void Read(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                string value = args[i + 1];
                switch (args[i])
                {
                    case "-epAutoTest":
                        _offline = value == "offline";
                        break;
                    case "-epCode":
                        NetWords.TryParse(value, out _code);
                        break;
                    case "-epResult":
                        _resultPath = value;
                        break;
                    case "-epDelay":
                        int.TryParse(value, out _delay);
                        break;
                    case "-epDrop":
                        int.TryParse(value, out _drop);
                        break;
                    case "-epRounds":
                        int.TryParse(value, out _rounds);
                        break;
                }
            }

            _joinAt = Time.realtimeSinceStartup + 3f;
            if (!string.IsNullOrEmpty(_resultPath))
            {
                File.WriteAllText(_resultPath, "START " + _code + "\n");
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            _gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");

            // Frames that print a log line are left out of the garbage figures (a log line in a
            // development build allocates its stack trace), as in the editor tests.
            Application.logMessageReceived += CountLog;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Application.logMessageReceived -= CountLog;
            _gc.Dispose();
        }

        private void CountLog(string message, string stack, LogType type)
        {
            _logs++;
        }

        private void Write(string line)
        {
            Debug.Log("[EdgePals autotest] " + line);
            if (!string.IsNullOrEmpty(_resultPath))
            {
                File.AppendAllText(_resultPath, line + "\n");
            }
        }

        private void Update()
        {
            if (!_joined && Time.realtimeSinceStartup >= _joinAt)
            {
                _joined = true;
                if (_offline)
                {
                    // Baseline: the same build racing alone, no networking at all.
                    var tracks = OnlineRoom.Tracks();
                    bool started = tracks.Count > 0 && SessionService.Ensure().StartSingleRace(tracks[0]);
                    Write("OFFLINE started=" + started);
                    return;
                }

                NetworkService net = NetworkService.Ensure();
                net.ForceLocal = true;
                net.SetTestConditions(_delay, _drop);
                net.ConnectionLost += () => Write("LOST");
                net.Join(_code);
                return;
            }

            NetworkService service = NetworkService.Existing;
            OnlineRoom room = service != null ? service.Room : null;
            if (room != null && room.LocalSlot >= 0 && !room.Slot(room.LocalSlot).Ready && room.Phase == RoomPhase.Lobby &&
                Time.realtimeSinceStartup - _readySentAt > 1f)
            {
                _readySentAt = Time.realtimeSinceStartup;
                room.SetReady(true);
                Write("JOINED slot " + room.LocalSlot);
            }

            Measure();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Results" && _resultsWritten > 0)
            {
                WritePoints();
                return;
            }

            if (!ServiceLocator.TryGet(out RaceManager manager) || ReferenceEquals(manager, _manager))
            {
                return;
            }

            _manager = manager;
            _manager.RaceCompleted += HandleCompleted;
            Array.Clear(_hasLast, 0, _hasLast.Length);
            _framesToLocalMove = -1;
            _framesSinceGo = 0;
        }

        private void Measure()
        {
            // The recorder reports the previous frame; skip it if that frame logged.
            bool logged = _logs != _seenLogs;
            _seenLogs = _logs;
            if (logged)
            {
                return;
            }

            // Baselines: connected in the lobby (no race), and the countdown (race scene, no states yet).
            NetworkService service = NetworkService.Existing;
            if (_manager == null && service != null && service.Room != null && service.Room.Phase == RoomPhase.Lobby && Time.frameCount % 2 == 0)
            {
                _gcLobby += _gc.LastValue;
                _lobbyFrames++;
            }

            if (_manager != null && (_manager.State == RaceState.Waiting || _manager.State == RaceState.Countdown))
            {
                _gcCountdown += _gc.LastValue;
                _countdownFrames++;
            }

            if (_manager == null || _manager.State != RaceState.Racing)
            {
                return;
            }

            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            float dt = Time.deltaTime;
            _framesSinceGo++;
            RaceParticipant player = _manager.Player;
            if (player != null)
            {
                if (_framesSinceGo == 1)
                {
                    _goDistance = player.DistanceTravelled;
                }
                else if (_framesToLocalMove < 0 && player.DistanceTravelled > _goDistance + 0.01f)
                {
                    _framesToLocalMove = _framesSinceGo;
                }
            }

            // Remote pets: how far each frame's movement strays from smooth running.
            for (int i = 0; i < field.Count && i < 4; i++)
            {
                RaceParticipant racer = field[i];
                if (racer.Runner == null || !racer.Runner.IsPuppet)
                {
                    continue;
                }

                float distance = racer.Runner.transform.position.z;
                if (_hasLast[i] && _manager.ElapsedSeconds > 1.5f && !racer.HasFinished)
                {
                    float step = distance - _lastDistance[i];
                    float expected = racer.Runner.ForwardSpeed * dt;
                    float stray = Mathf.Abs(step - expected);
                    _maxJump = Mathf.Max(_maxJump, stray);
                    _teleports += stray > 1f ? 1 : 0;
                }

                _lastDistance[i] = distance;
                _hasLast[i] = true;
            }

            _racingFrames++;
            if (_framesSinceGo > 30)
            {

                _gcRacing += _gc.LastValue;
                _gcFrames++;
            }
        }

        private void HandleCompleted(RaceResults results)
        {
            _resultsWritten++;
            var line = new StringBuilder("RESULT round=" + _resultsWritten + " order=");
            for (int i = 0; i < results.Placings.Count; i++)
            {
                line.Append(i > 0 ? "," : string.Empty).Append(results.Placings[i].RacerId).Append(':').Append(results.Placings[i].Position);
            }

            Write(line.ToString());
            Write("SMOOTH maxStray=" + _maxJump.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " teleports=" + _teleports + " frames=" + _racingFrames);
            Write("LOCAL framesToMove=" + _framesToLocalMove);
            Write("GC avgBytesPerFrame=" + (_gcFrames > 0 ? _gcRacing / _gcFrames : 0) + " lobby=" + (_lobbyFrames > 0 ? _gcLobby / _lobbyFrames : 0) +
                  " countdown=" + (_countdownFrames > 0 ? _gcCountdown / _countdownFrames : 0));
            _gcLobby = 0;
            _lobbyFrames = 0;
            _gcCountdown = 0;
            _countdownFrames = 0;
            _maxJump = 0f;
            _teleports = 0;
            _racingFrames = 0;
            _gcRacing = 0;
            _gcFrames = 0;
        }

        /// <summary>Cup points once the round is recorded (the Results scene), the same moment the host reads them.</summary>
        private void WritePoints()
        {
            var line = new StringBuilder("POINTS round=" + _resultsWritten + " points=");
            if (ServiceLocator.TryGet(out SessionService sessions) && sessions.Current != null && sessions.Current.Standings != null)
            {
                bool first = true;
                foreach (CupEntry entry in sessions.Current.Standings.Ranked)
                {
                    line.Append(first ? string.Empty : ",").Append(entry.RacerId).Append(':').Append(entry.Points);
                    first = false;
                }
            }

            Write(line.ToString());
            if (_resultsWritten >= _rounds)
            {
                Write("DONE");
                Invoke(nameof(Quit), 3f);
            }
        }

        private void Quit()
        {
            NetworkService.Existing?.Leave();
            Application.Quit();
        }
    }
}
#endif
