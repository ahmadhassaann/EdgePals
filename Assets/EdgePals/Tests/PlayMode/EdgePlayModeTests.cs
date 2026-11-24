using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using EdgePals.Core;
using EdgePals.Edge.Experiments;
using EdgePals.Race;
using EdgePals.Session;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P14 with the real race: turning the SIMULATED edge layer on (live simulation and
    /// recording) changes nothing in the race results; and (explicit) recording the default
    /// workload - the three Sunny Cup tracks raced by the pets - into Data/Edge/Recordings.
    /// </summary>
    public sealed class EdgePlayModeTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EdgeLab.LiveEnabled = false;
            EdgeLab.RecordRaces = false;
            EdgeLab.RecordFolder = null;
            if (ServiceLocator.TryGet(out SessionService service) && service.Current != null)
            {
                service.Shutdown();
            }

            ServiceLocator.Clear();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EdgeLayerOnOrOff_RaceResultsAreIdentical()
        {
            EdgeLab.LiveEnabled = false;
            EdgeLab.RecordRaces = false;
            string off = null;
            string offTimes = null;
            yield return RunStandaloneRace((r, t) => { off = r; offTimes = t; });
            string again = null;
            string againTimes = null;
            yield return RunStandaloneRace((r, t) => { again = r; againTimes = t; });

            EdgeLab.LiveEnabled = true;
            EdgeLab.RecordRaces = true;
            EdgeLab.RecordFolder = Path.Combine(Application.temporaryCachePath, "edge_test_recordings");
            string recorded = null;
            System.Action<string> onRecorded = p => recorded = p;
            EdgeLab.Recorded += onRecorded;
            string on = null;
            string onTimes = null;
            yield return RunStandaloneRace((r, t) => { on = r; onTimes = t; });
            EdgeLab.Recorded -= onRecorded;

            // Like the P01 determinism test: places, obstacle hits and every AI racer's actions
            // must match exactly; finish times follow editor frame timing (logged, off vs off too).
            Debug.Log("[EdgePals test] P14 edge layer off/on: " + on + " || finish times off: " + offTimes + "| off again: " + againTimes +
                      "| on: " + onTimes);
            Assert.IsNotNull(off);
            Assert.AreEqual(off, again, "Two plain runs match (determinism baseline).");
            Assert.AreEqual(off, on, "The SIMULATED edge layer must not change the race.");
            Assert.IsNotNull(recorded, "The race's REAL events were recorded.");
            Assert.Greater(RaceEventRecording.Read(File.ReadAllBytes(recorded), out _).Count, 500);
            Directory.Delete(EdgeLab.RecordFolder, true);
        }

        /// <summary>Records the default workload. Explicit: run it when the race changes, then re-run the experiment.</summary>
        [UnityTest]
        [Explicit]
        [Category("EdgeData")]
        [Timeout(900000)]
        public IEnumerator RecordDefaultWorkload_SunnyCupTracks()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SessionCatalog>("Assets/EdgePals/Data/Session/SessionCatalog.asset");
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "EdgePals", "Data", "Edge", "Recordings"));
            Directory.CreateDirectory(folder);
            EdgeLab.RecordRaces = true;
            EdgeLab.RecordFolder = folder;
            var saved = new List<string>();
            System.Action<string> onRecorded = saved.Add;
            EdgeLab.Recorded += onRecorded;
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            foreach (EdgePals.Data.TrackDefinition track in catalog.Cups[0].Rounds)
            {
                ServiceLocator.TryGet(out RaceManager previous);
                Assert.IsTrue(service.StartSingleRace(track));
                float started = Time.realtimeSinceStartup;
                int before = saved.Count;
                while (saved.Count == before && Time.realtimeSinceStartup - started < 240f)
                {
                    Time.timeScale = SceneManager.GetActiveScene().name == "Race01" ? 8f : 1f;
                    yield return null;
                }

                Time.timeScale = 1f;
                Assert.Greater(saved.Count, before, "Race on " + track.TrackId + " was not recorded.");
                string stable = Path.Combine(folder, track.TrackId + ".bytes");
                if (File.Exists(stable))
                {
                    File.Delete(stable);
                }

                File.Move(saved[saved.Count - 1], stable);
                for (int i = 0; i < 120; i++)
                {
                    yield return null;
                }
            }

            EdgeLab.Recorded -= onRecorded;
            UnityEditor.AssetDatabase.Refresh();
            Debug.Log("[EdgePals test] P14 recorded " + saved.Count + " races into " + folder);
#else
            yield break;
#endif
        }

        /// <summary>A standalone Race01 race (no session) to the end; reports every racer's place and time.</summary>
        private static IEnumerator RunStandaloneRace(System.Action<string, string> report)
        {
            ServiceLocator.Clear();
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceEvents events));
            RaceResults results = null;
            manager.RaceCompleted += r => results = r;
            var actions = new StringBuilder[8];
            for (int i = 0; i < actions.Length; i++)
            {
                actions[i] = new StringBuilder();
            }

            System.Action<RaceEventData> onEvent = e =>
            {
                if (e.RacerId < 0 || e.RacerId >= actions.Length)
                {
                    return;
                }

                if (e.Type == RaceEventType.Jumped || e.Type == RaceEventType.Slid || e.Type == RaceEventType.ObstacleHit)
                {
                    actions[e.RacerId].Append(e.Type.ToString()[0]);
                }
                else if (e.Type == RaceEventType.LaneChanged)
                {
                    actions[e.RacerId].Append('L').Append(e.ValueA);
                }
            };
            events.Any += onEvent;
            Time.timeScale = 8f;
            float started = Time.realtimeSinceStartup;
            while (results == null && Time.realtimeSinceStartup - started < 240f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            events.Any -= onEvent;
            Assert.IsNotNull(results, "The race did not finish.");
            var b = new StringBuilder();
            var times = new StringBuilder();
            foreach (RacerResult r in results.Placings)
            {
                b.Append(r.RacerId).Append(":place ").Append(r.Position).Append(" hits ").Append(r.ObstacleHits).Append(' ');
                times.Append(r.RacerId).Append(':').Append(r.Finished ? r.FinishTime.ToString("0.000") : "dnf").Append(' ');
            }

            for (int i = 1; i < 4; i++)
            {
                b.Append("| AI ").Append(i).Append(' ').Append(actions[i]);
            }

            report(b.ToString(), times.ToString());
        }
    }
}
