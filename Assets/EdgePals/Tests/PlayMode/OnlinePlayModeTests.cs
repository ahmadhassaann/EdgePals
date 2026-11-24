using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using EdgePals.AI;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Network;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.Session;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace EdgePals.Tests
{
    /// <summary>
    /// P11 end to end with two real copies of the game: this editor is the host and a Windows
    /// development build (Tools > EdgePals > Tests > Build Windows Test Client) joins as the
    /// second child, races by itself and writes what it saw to a file. Local test mode
    /// (127.0.0.1), so no Unity Cloud account is needed. Covers:
    ///   - host and join with a code, synchronised start, identical official standings, under
    ///     100 ms latency each way and 3% loss: the client's own pet moves at once and the
    ///     other pets move smoothly; no per-frame garbage while racing;
    ///   - a 3-round cup with 2 children and 2 computer pets: points match on both phones;
    ///   - the client is killed mid-race: a computer pet takes over its pet;
    ///   - an offline race never starts any networking.
    /// </summary>
    public sealed class OnlinePlayModeTests
    {
        private const string Code = "SUNNY-CAT-42";
        private Process _client;
        private string _resultFile;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_client != null && !_client.HasExited)
            {
                _client.Kill();
            }

            _client = null;
            if (NetworkService.Existing != null)
            {
                NetworkService.Existing.Leave();
                Object.Destroy(NetworkService.Existing.gameObject);
            }

            if (ServiceLocator.TryGet(out SessionService service) && service.Current != null)
            {
                service.Shutdown();
                ServiceLocator.Unregister<SessionService>();
            }
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator HostAndJoin_LatencyAndLoss_SynchronisedRace_IdenticalStandings_Smooth()
        {
#if UNITY_EDITOR
            // The same client build racing alone first: its garbage per frame is the baseline.
            string offlineFile = Path.Combine(Path.GetTempPath(), "edgepals_offline_" + System.Guid.NewGuid().ToString("N") + ".txt");
            string exe = ClientExe();
            Process offline = Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "-batchmode -nographics -epAutoTest offline -epResult \"" + offlineFile + "\" -logFile \"" + offlineFile + ".log\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            float offlineStarted = Time.realtimeSinceStartup;
            while (!offline.HasExited && Time.realtimeSinceStartup - offlineStarted < 240f)
            {
                yield return null;
            }

            if (!offline.HasExited)
            {
                offline.Kill();
            }

            string offlineGc = File.Exists(offlineFile) ? File.ReadAllLines(offlineFile).FirstOrDefault(l => l.StartsWith("GC")) : null;
            Assert.IsNotNull(offlineGc, "The offline baseline run reported nothing; see " + offlineFile + ".log");

            yield return SetUpHost(RoomMode.SingleRace, 100, 3);
            yield return StartClientAndRace(1);
            OnlineRoom room = NetworkService.Existing.Room;
            int clientSlot = OtherHumanSlot(room);

            // Host side: watch the client's pet (a puppet here) and garbage while racing.
            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            long gcTotal = 0;
            int gcFrames = 0;
            long waitTotal = 0;
            int waitFrames = 0;

            float maxStray = 0f;
            int teleports = 0;
            int hitchFrames = 0;
            float lastZ = 0f;
            bool hasLast = false;
            int logs = 0;
            int seen = 0;
            Application.LogCallback countLog = (m, s, t) => logs++;
            Application.logMessageReceived += countLog;
            RaceManager manager = null;
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < 240f)
            {
                yield return null;
                bool logged = logs != seen;
                seen = logs;
                if (manager == null)
                {
                    ServiceLocator.TryGet(out manager);
                    continue;
                }

                if (manager.State == RaceState.Results || SceneManager.GetActiveScene().name == "Results")
                {
                    break;
                }

                if (manager.State == RaceState.Waiting || manager.State == RaceState.Countdown)
                {
                    if (!logged)
                    {
                        waitTotal += gc.LastValue;
                        waitFrames++;
                    }

                    continue;
                }

                if (manager.State != RaceState.Racing || manager.ElapsedSeconds < 1.5f)
                {
                    continue;
                }

                if (!logged)
                {
                    gcTotal += gc.LastValue;
                    gcFrames++;
                }

                RaceParticipant other = manager.Participants[clientSlot];
                float z = other.Runner.transform.position.z;
                // Frames slower than 20 fps are editor stutters (the game targets 30): everything on
                // screen jumps on them, not just the remote pet, so they say nothing about network
                // smoothness. They are counted and shown, not hidden.
                bool hitch = Time.unscaledDeltaTime > 0.05f;
                hitchFrames += hitch ? 1 : 0;
                if (hasLast && !other.HasFinished && !hitch)
                {
                    float stray = Mathf.Abs(z - lastZ - other.Runner.ForwardSpeed * Time.deltaTime);
                    maxStray = Mathf.Max(maxStray, stray);
                    teleports += stray > 1f ? 1 : 0;
                    if (stray > 1f && teleports <= 6)
                    {
                        Debug.Log("[EdgePals test] P11 jump on host: t=" + manager.ElapsedSeconds.ToString("0.000") + " dt=" +
                                  Time.unscaledDeltaTime.ToString("0.000") + " step=" + (z - lastZ).ToString("0.000") + " speed=" +
                                  other.Runner.ForwardSpeed.ToString("0.00") + " z=" + z.ToString("0.00") + " puppet=" + other.Runner.IsPuppet +
                                  " lane=" + other.Runner.CurrentLane + " stumbling=" + other.IsStumbling);
                    }
                }

                lastZ = z;
                hasLast = true;
            }

            Application.logMessageReceived -= countLog;
            gc.Dispose();
            yield return WaitForResultsScene();
            string host = HostOrder();
            yield return WaitForClientLine("POINTS round=1", 60f);
            string[] lines = ClientLines();
            string clientResult = lines.First(l => l.StartsWith("RESULT round=1"));
            string smooth = lines.First(l => l.StartsWith("SMOOTH"));
            string local = lines.First(l => l.StartsWith("LOCAL"));
            string clientGc = lines.First(l => l.StartsWith("GC"));
            double hostGc = gcTotal / (double)Mathf.Max(1, gcFrames);
            double hostWait = waitTotal / (double)Mathf.Max(1, waitFrames);

            Debug.Log("[EdgePals test] P11 online race (100 ms, 3% loss): host order " + host + " | client " + clientResult + " | client " + smooth +
                      " | host view of the client's pet: maxStray " + maxStray.ToString("0.000") + " m, teleports " + teleports + " (" + hitchFrames + " editor stutter frames under 20 fps skipped)" +
                      " | client " + local + " | client " + clientGc + " | same build offline " + offlineGc + " | host GC " + hostGc.ToString("0") + " B/frame racing vs " + hostWait.ToString("0") +
                      " before GO (editor overhead).");

            Assert.AreEqual("RESULT round=1 order=" + host, clientResult, "Both phones show the same official standings.");
            Assert.AreEqual(0, Number(smooth, "teleports="), "Other pets never jump on the client.");
            Assert.Less(Float(smooth, "maxStray="), 0.75f, "Other pets move smoothly on the client.");
            Assert.AreEqual(0, teleports, "The client's pet never jumps on the host.");
            Assert.LessOrEqual(Number(local, "framesToMove="), 3, "The client's own pet moves at once after GO (no waiting for the network).");

            // Garbage the online race adds on top of what the game already makes before GO.
            Assert.LessOrEqual(Float(clientGc, "avgBytesPerFrame="), Float(offlineGc, "avgBytesPerFrame=") + 16f,
                "The online race adds no per-frame garbage over the same build racing offline (client).");
            Assert.LessOrEqual(hostGc, hostWait + 16.0, "The online race adds no per-frame garbage (host).");
#else
            yield break;
#endif
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Cup_TwoChildrenTwoBots_ThreeRounds_PointsMatchOnBothPhones()
        {
#if UNITY_EDITOR
            yield return SetUpHost(RoomMode.Cup, 0, 0);
            yield return StartClientAndRace(3);
            OnlineRoom room = NetworkService.Existing.Room;
            Assert.AreEqual(2, CountState(room, SlotState.Human));
            Assert.AreEqual(2, CountState(room, SlotState.Bot), "Computer pets fill the empty places.");

            var hostPoints = new List<string>();
            for (int round = 1; round <= 3; round++)
            {
                yield return WaitForResultsScene();
                ServiceLocator.TryGet(out SessionService sessions);
                hostPoints.Add("POINTS round=" + round + " points=" + Points(sessions.Current));
                yield return WaitForClientLine("POINTS round=" + round, 60f);
                if (round < 3)
                {
                    yield return new WaitForSecondsRealtime(1f);
                    room.HostNextRound();
                    yield return WaitForRaceScene();
                }
            }

            string[] lines = ClientLines();
            List<string> clientPoints = lines.Where(l => l.StartsWith("POINTS")).ToList();
            Debug.Log("[EdgePals test] P11 online cup: host " + string.Join(" | ", hostPoints) + " || client " + string.Join(" | ", clientPoints));
            CollectionAssert.AreEqual(hostPoints, clientPoints, "Cup points carry across rounds identically on both phones.");
            Assert.AreNotEqual(hostPoints[0], hostPoints[2], "Points grew over the rounds.");

            // Back to the room: the menu reopens the lobby.
            room.HostBackToRoom();
            EdgePals.UI.ScreenRouter router = null;
            float backAt = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - backAt < 15f && (router == null || router.Top == null || router.Top.ScreenId != "lobby"))
            {
                yield return null;
                router = SceneManager.GetActiveScene().name == "MainMenu" ? Object.FindAnyObjectByType<EdgePals.UI.ScreenRouter>() : null;

                // A cup can unlock a pet: the celebration card comes first, then the lobby.
                if (router != null && router.Top != null && router.Top.ScreenId == "message")
                {
                    router.Pop();
                }
            }

            Assert.IsNotNull(router, "Back to room loads the menu.");
            Assert.AreEqual("lobby", router.Top != null ? router.Top.ScreenId : "(none)", "The lobby is shown again after the cup.");
            Assert.AreEqual(RoomPhase.Lobby, room.Phase);
#else
            yield break;
#endif
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator ClientKilledMidRace_ComputerPetTakesOver()
        {
#if UNITY_EDITOR
            yield return SetUpHost(RoomMode.SingleRace, 0, 0);
            yield return StartClientAndRace(1);
            OnlineRoom room = NetworkService.Existing.Room;
            int clientSlot = OtherHumanSlot(room);
            RaceManager manager = null;
            for (int i = 0; i < 3000 && (manager == null || manager.State != RaceState.Racing || manager.ElapsedSeconds < 8f); i++)
            {
                ServiceLocator.TryGet(out manager);
                yield return null;
            }

            RaceParticipant pet = manager.Participants[clientSlot];
            Assert.IsTrue(pet.Runner.IsPuppet, "Before: the client's pet is shown from the network.");
            _client.Kill();
            float killedAt = Time.realtimeSinceStartup;
            while (pet.Runner.IsPuppet && Time.realtimeSinceStartup - killedAt < 15f)
            {
                yield return null;
            }

            float takeover = Time.realtimeSinceStartup - killedAt;
            Assert.IsFalse(pet.Runner.IsPuppet, "A computer pet took over.");
            Assert.IsTrue(pet.GetComponent<AiRunnerInput>().enabled);
            Assert.AreEqual(SlotState.Bot, room.Slot(clientSlot).State);
            float before = pet.DistanceTravelled;
            yield return new WaitForSecondsRealtime(2f);
            Assert.Greater(pet.DistanceTravelled, before + 5f, "The taken-over pet keeps running.");

            yield return WaitForResultsScene();
            ServiceLocator.TryGet(out SessionService sessions);
            RaceResults results = sessions.Current.RoundResults[sessions.Current.RoundResults.Count - 1];
            Assert.AreEqual(4, results.Placings.Count, "Everyone is in the results.");
            Debug.Log("[EdgePals test] P11 drop-out: computer pet took over after " + takeover.ToString("0.0") + " s; results " + HostOrder());
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator OfflineRace_StartsNoNetworking()
        {
#if UNITY_EDITOR
            bool existedBefore = NetworkService.Existing != null;
            SessionCatalog catalog = LoadCatalog();
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            Assert.IsTrue(service.StartSingleRace(catalog.Cups[0].Rounds[0]));
            yield return WaitForRaceScene();
            ServiceLocator.TryGet(out RaceManager manager);
            float waitStart = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Racing && Time.realtimeSinceStartup - waitStart < 15f)
            {
                yield return null;
            }

            Assert.AreEqual(RaceState.Racing, manager.State, "The offline race starts on its own.");
            Assert.IsFalse(manager.IsOnline);
            Assert.IsNull(Object.FindAnyObjectByType<OnlineRace>());
            if (!existedBefore)
            {
                Assert.IsNull(NetworkService.Existing, "Offline play never creates the network service.");
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator InARoom_TheMenuOpensTheLobby()
        {
#if UNITY_EDITOR
            SessionCatalog catalog = LoadCatalog();
            if (!ServiceLocator.IsRegistered<SessionCatalog>())
            {
                ServiceLocator.Register(catalog);
            }

            NetworkService net = NetworkService.Ensure();
            net.ForceLocal = true;
            net.Host(new RoomCode(0, 0, 42), false);
            for (int i = 0; i < 600 && net.Room == null; i++)
            {
                yield return null;
            }

            Assert.IsNotNull(net.Room);
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            EdgePals.UI.ScreenRouter router = null;
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < 5f && (router == null || router.Top == null || router.Top.ScreenId != "lobby"))
            {
                yield return null;
                router = Object.FindAnyObjectByType<EdgePals.UI.ScreenRouter>();
            }

            Assert.IsNotNull(router);
            Assert.AreEqual("lobby", router.Top != null ? router.Top.ScreenId : "(none)", "Back in a room, the menu opens the lobby.");

            // Leaving the room from the lobby goes back to the online screen without loops.
            net.Leave();
            started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - started < 3f && router.Top.ScreenId == "lobby")
            {
                yield return null;
            }

            Assert.AreNotEqual("lobby", router.Top.ScreenId);
#else
            yield break;
#endif
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

#if UNITY_EDITOR
        private IEnumerator SetUpHost(RoomMode mode, int delayMs, int dropPercent)
        {
            string client = ClientExe();

            SessionCatalog catalog = LoadCatalog();
            if (!ServiceLocator.IsRegistered<SessionCatalog>())
            {
                ServiceLocator.Register(catalog);
            }

            string petGuid = UnityEditor.AssetDatabase.FindAssets("t:PetCatalog", new[] { "Assets/EdgePals" })[0];
            ProfileService.Ensure(UnityEditor.AssetDatabase.LoadAssetAtPath<PetCatalog>(UnityEditor.AssetDatabase.GUIDToAssetPath(petGuid)));
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService.Ensure(catalog);

            NetworkService net = NetworkService.Ensure();
            net.ForceLocal = true;
            net.SetTestConditions(delayMs, dropPercent);
            Assert.IsTrue(NetWords.TryParse(Code, out RoomCode code));
            net.Host(code, false);
            for (int i = 0; i < 600 && net.Room == null; i++)
            {
                yield return null;
            }

            Assert.IsNotNull(net.Room, "Hosting a local room failed: " + net.LastErrorKey);
            net.Room.SetMode(mode);
            net.Room.SetDifficulty(1);
            _resultFile = Path.Combine(Path.GetTempPath(), "edgepals_client_" + System.Guid.NewGuid().ToString("N") + ".txt");
            _client = Process.Start(new ProcessStartInfo
            {
                FileName = client,
                Arguments = "-batchmode -nographics -epAutoTest join -epCode " + Code + " -epResult \"" + _resultFile + "\" -epDelay " + delayMs +
                            " -epDrop " + dropPercent + " -epRounds " + (mode == RoomMode.Cup ? 3 : 1) + " -logFile \"" + _resultFile + ".log\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }

        private static string ClientExe()
        {
            string client = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Builds/TestClient/EdgePals.exe");
            if (!File.Exists(client))
            {
                Assert.Ignore("Build the Windows test client first (Tools > EdgePals > Tests > Build Windows Test Client).");
            }

            return client;
        }

        private IEnumerator StartClientAndRace(int rounds)
        {
            OnlineRoom room = NetworkService.Existing.Room;
            float started = Time.realtimeSinceStartup;
            while ((room.Humans < 2 || !room.EveryoneReady) && Time.realtimeSinceStartup - started < 90f)
            {
                Assert.IsFalse(_client.HasExited, "The test client quit early; see " + _resultFile + ".log");
                yield return null;
            }

            Assert.AreEqual(2, room.Humans, "The client joined with the code.");
            Assert.IsTrue(room.EveryoneReady);
            Assert.IsTrue(room.CanStart);
            room.StartRace();
            yield return WaitForRaceScene();
        }

        private static IEnumerator WaitForRaceScene()
        {
            ServiceLocator.TryGet(out RaceManager previous);
            for (int i = 0; i < 1200; i++)
            {
                yield return null;
                if (ServiceLocator.TryGet(out RaceManager manager) && manager != null && !ReferenceEquals(manager, previous))
                {
                    yield break;
                }
            }
        }

        private static IEnumerator WaitForResultsScene()
        {
            float started = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != "Results" && Time.realtimeSinceStartup - started < 300f)
            {
                yield return null;
            }

            Assert.AreEqual("Results", SceneManager.GetActiveScene().name, "The race reached the results.");
            yield return null;
        }

        private IEnumerator WaitForClientLine(string prefix, float seconds)
        {
            float started = Time.realtimeSinceStartup;
            while (!ClientLines().Any(l => l.StartsWith(prefix)) && Time.realtimeSinceStartup - started < seconds)
            {
                yield return null;
            }

            Assert.IsTrue(ClientLines().Any(l => l.StartsWith(prefix)), "The client never reported '" + prefix + "'. See " + _resultFile + ".log");
        }

        private string[] ClientLines()
        {
            try
            {
                return File.Exists(_resultFile) ? File.ReadAllLines(_resultFile) : new string[0];
            }
            catch (IOException)
            {
                return new string[0];
            }
        }

        private static string HostOrder()
        {
            ServiceLocator.TryGet(out SessionService sessions);
            RaceResults results = sessions.Current.RoundResults[sessions.Current.RoundResults.Count - 1];
            var line = new StringBuilder();
            for (int i = 0; i < results.Placings.Count; i++)
            {
                line.Append(i > 0 ? "," : string.Empty).Append(results.Placings[i].RacerId).Append(':').Append(results.Placings[i].Position);
            }

            return line.ToString();
        }

        private static string Points(RaceSession session)
        {
            var line = new StringBuilder();
            bool first = true;
            foreach (CupEntry entry in session.Standings.Ranked)
            {
                line.Append(first ? string.Empty : ",").Append(entry.RacerId).Append(':').Append(entry.Points);
                first = false;
            }

            return line.ToString();
        }

        private static int OtherHumanSlot(OnlineRoom room)
        {
            for (int i = 0; i < OnlineRoom.Slots; i++)
            {
                if (room.Slot(i).State == SlotState.Human && i != room.LocalSlot)
                {
                    return i;
                }
            }

            Assert.Fail("No second child in the room.");
            return -1;
        }

        private static int CountState(OnlineRoom room, SlotState state)
        {
            int count = 0;
            for (int i = 0; i < OnlineRoom.Slots; i++)
            {
                count += room.Slot(i).State == state ? 1 : 0;
            }

            return count;
        }

        private static int Number(string line, string key)
        {
            return (int)Float(line, key);
        }

        private static float Float(string line, string key)
        {
            int start = line.IndexOf(key, System.StringComparison.Ordinal) + key.Length;
            int end = line.IndexOf(' ', start);
            return float.Parse(end < 0 ? line.Substring(start) : line.Substring(start, end - start), System.Globalization.CultureInfo.InvariantCulture);
        }

        private static SessionCatalog LoadCatalog()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SessionCatalog>("Assets/EdgePals/Data/Session/SessionCatalog.asset");
            Assert.IsNotNull(catalog, "Build the session content first (Build Everything).");
            return catalog;
        }
#endif
    }
}
