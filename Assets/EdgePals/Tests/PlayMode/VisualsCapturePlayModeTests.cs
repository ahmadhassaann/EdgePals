using System.Collections;
using System.IO;
using EdgePals.Core;
using EdgePals.Race;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// Plays Race01 and photographs it at the start, mid-race and near the finish on the Low
    /// and High tiers, saving PNGs to _TempPlanning/Screenshots/. Also checks the render budget
    /// across the whole race and fails if it is over.
    ///
    /// Unity's render statistics are not collected in batch mode, so the budget is estimated
    /// here instead: every enabled renderer whose bounds touch the camera frustum counts one
    /// draw per material (plus one shadow-map draw per caster on the High tier), and its mesh
    /// triangles. Bounds are padded for the curved world, so the estimate errs high.
    /// </summary>
    public sealed class VisualsCapturePlayModeTests
    {
        private const float TimeScale = 3f;
        private const float TimeoutRealSeconds = 180f;
        private const int MaxDraws = 100;
        private const int MaxTriangles = 80000;
        private const int MaxParticles = 150;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Race01_LooksAndBudget_LowAndHighTier()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);

            long worstDraws = 0;
            long worstTriangles = 0;
            int worstParticles = 0;
            string worstWhere = string.Empty;

            foreach (DeviceTier tier in new[] { DeviceTier.Low, DeviceTier.High })
            {
                DeviceTierService.ApplyQualityLevel(tier);
                yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
                Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager), "Race01 has no RaceManager.");

                Camera camera = Camera.main;
                Assert.IsNotNull(camera, "Race01 has no main camera.");

                Time.timeScale = TimeScale;
                float started = Time.realtimeSinceStartup;
                bool shotStart = false;
                bool shotMid = false;
                bool shotEnd = false;
                string label = tier.ToString();

                while (manager.State != RaceState.RaceComplete && manager.State != RaceState.Results &&
                       Time.realtimeSinceStartup - started < TimeoutRealSeconds)
                {
                    yield return null;

                    if (manager.State == RaceState.Racing && Time.frameCount % 5 == 0)
                    {
                        EstimateVisible(camera, tier == DeviceTier.High, out long draws, out long tris);
                        if (draws > worstDraws || tris > worstTriangles)
                        {
                            RaceParticipant leader = manager.Player;
                            worstWhere = tier + " at " + (leader != null ? leader.DistanceTravelled.ToString("0") : "?") + "m: " +
                                         draws + " draws, " + tris + " tris. " + Breakdown(camera);
                        }

                        worstDraws = System.Math.Max(worstDraws, draws);
                        worstTriangles = System.Math.Max(worstTriangles, tris);
                        worstParticles = System.Math.Max(worstParticles, CountParticles());
                    }

                    RaceParticipant player = manager.Player;
                    float distance = player != null ? player.DistanceTravelled : 0f;

                    if (!shotStart && manager.State == RaceState.Racing && manager.ElapsedSeconds > 1.2f)
                    {
                        shotStart = true;
                        yield return Capture(camera, Path.Combine(folder, "P02_" + label + "_1_Start.png"));
                    }
                    else if (!shotMid && distance > manager.FinishDistance * 0.5f)
                    {
                        shotMid = true;
                        yield return Capture(camera, Path.Combine(folder, "P02_" + label + "_2_Mid.png"));
                    }
                    else if (!shotEnd && distance > manager.FinishDistance - 25f)
                    {
                        shotEnd = true;
                        yield return Capture(camera, Path.Combine(folder, "P02_" + label + "_3_Finish.png"));
                    }
                }

                Time.timeScale = 1f;

                Assert.IsTrue(shotStart && shotMid && shotEnd, "Not every screenshot was taken on " + label + ".");
            }

            Debug.Log("[EdgePals test] Estimated render budget over the race: worst draws " + worstDraws +
                      ", worst triangles " + worstTriangles + ". Screenshots in " + folder);

            Debug.Log("[EdgePals test] Last new worst frame: " + worstWhere);
            Assert.LessOrEqual(worstDraws, MaxDraws, "Too many draws.");
            Debug.Log("[EdgePals test] Worst live particles over the race: " + worstParticles + " (limit " + MaxParticles + ").");
            Assert.LessOrEqual(worstParticles, MaxParticles, "Too many live particles.");
            Assert.LessOrEqual(worstTriangles, MaxTriangles, "Too many triangles.");
        }

        /// <summary>
        /// P07: every world on the Low tier. Races each world's single-world track and the Grand
        /// Tour (which crosses four gateways) in Race01, and checks draws, triangles, live
        /// particles and per-frame GC (racing average against the same scene's pre-GO baseline).
        /// </summary>
        [UnityTest]
        public IEnumerator EveryWorld_LowTier_BudgetAndGC()
        {
#if UNITY_EDITOR
            string[] tracks =
            {
                "Track_River_01", "Track_Snow_01", "Track_Desert_01", "Track_Volcano_01", "Track_GrandTour_01"
            };

            DeviceTierService.ApplyQualityLevel(DeviceTier.Low);
            var report = new System.Text.StringBuilder("[EdgePals test] P07 Low tier per track:");
            var failures = new System.Text.StringBuilder();

            foreach (string trackName in tracks)
            {
                var track = UnityEditor.AssetDatabase.LoadAssetAtPath<EdgePals.Data.TrackDefinition>("Assets/EdgePals/Data/Tracks/" + trackName + ".asset");
                Assert.IsNotNull(track, trackName + " is missing - build the world content first.");

                UnityEngine.Events.UnityAction<Scene, LoadSceneMode> swap = (scene, mode) =>
                {
                    if (ServiceLocator.TryGet(out EdgePals.Gameplay.RaceDirector director))
                    {
                        director.SetTrack(track);
                    }
                };
                SceneManager.sceneLoaded += swap;
                yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
                SceneManager.sceneLoaded -= swap;

                Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager), "Race01 has no RaceManager.");
                Camera camera = Camera.main;
                ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");

                // Debug logs (e.g. "Pet stumbled", compiled out of release builds) allocate kilobytes
                // each; frames that logged are left out so the figure is the game's own steady state.
                int logs = 0;
                int seenLogs = 0;
                bool sampledLastFrame = false;
                Application.LogCallback countLog = (message, stack, type) => logs++;
                Application.logMessageReceived += countLog;
                long draws = 0;
                long tris = 0;
                int particles = 0;
                long waitingTotal = 0;
                int waitingFrames = 0;
                long racingTotal = 0;
                int racingFrames = 0;
                string worstWhere = string.Empty;

                Time.timeScale = 6f;
                float started = Time.realtimeSinceStartup;
                while (manager.State != RaceState.RaceComplete && manager.State != RaceState.Results &&
                       Time.realtimeSinceStartup - started < 150f)
                {
                    yield return null;
                    bool logged = logs != seenLogs;
                    seenLogs = logs;
                    if (manager.State == RaceState.Waiting || manager.State == RaceState.Countdown)
                    {
                        if (!logged)
                        {
                            waitingTotal += gc.Valid ? gc.LastValue : 0;
                            waitingFrames++;
                        }

                        continue;
                    }

                    if (manager.State != RaceState.Racing)
                    {
                        continue;
                    }

                    // The budget sample below allocates (FindObjectsByType, frustum planes); the GC
                    // reading after a sampled frame is the test's, not the game's, so it is skipped.
                    if (!logged && !sampledLastFrame)
                    {
                        racingTotal += gc.Valid ? gc.LastValue : 0;
                        racingFrames++;
                    }

                    sampledLastFrame = false;
                    if (Time.frameCount % 4 == 0)
                    {
                        EstimateVisible(camera, false, out long d, out long t);
                        sampledLastFrame = true;
                        if (d > draws || t > tris)
                        {
                            RaceParticipant player = manager.Player;
                            worstWhere = (player != null ? player.DistanceTravelled.ToString("0") : "?") + "m (" + d + "d/" + t + "t) " + Breakdown(camera);
                        }

                        draws = System.Math.Max(draws, d);
                        tris = System.Math.Max(tris, t);
                        particles = Mathf.Max(particles, CountParticles());
                    }
                }

                gc.Dispose();
                Application.logMessageReceived -= countLog;
                Time.timeScale = 1f;
                double racingAverage = racingTotal / (double)Mathf.Max(1, racingFrames);
                double waitingAverage = waitingTotal / (double)Mathf.Max(1, waitingFrames);
                report.Append("\n  ").Append(trackName).Append(": ").Append(draws).Append(" draws, ").Append(tris).Append(" tris, ")
                      .Append(particles).Append(" particles, GC ").Append(racingAverage.ToString("0")).Append(" B/frame racing vs ")
                      .Append(waitingAverage.ToString("0")).Append(" before GO; worst at ").Append(worstWhere);

                if (draws > MaxDraws || tris > MaxTriangles || particles > MaxParticles || racingAverage > waitingAverage + 32.0 || racingFrames == 0)
                {
                    failures.Append(trackName).Append(' ');
                }
            }

            DeviceTierService.ApplyQualityLevel(DeviceTier.Medium);
            Debug.Log(report.ToString());
            Assert.AreEqual(string.Empty, failures.ToString(), "Over budget on the Low tier: " + failures + report);
#else
            yield break;
#endif
        }

        /// <summary>The biggest visible contributors, grouped by parent/object name: "name drawsD/trisT".</summary>
        private static string Breakdown(Camera camera)
        {
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            var draws = new System.Collections.Generic.Dictionary<string, long>();
            var tris = new System.Collections.Generic.Dictionary<string, long>();
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || !GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                {
                    continue;
                }

                Transform t = renderer.transform;
                string key = (t.parent != null ? t.parent.name + "/" : string.Empty) + t.name;
                key = key.Replace("(Clone)", string.Empty);
                draws.TryGetValue(key, out long d);
                draws[key] = d + renderer.sharedMaterials.Length;
                var filter = renderer.GetComponent<MeshFilter>();
                long count = 0;
                if (filter != null && filter.sharedMesh != null)
                {
                    for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                    {
                        count += filter.sharedMesh.GetIndexCount(i) / 3;
                    }
                }

                tris.TryGetValue(key, out long tr);
                tris[key] = tr + count;
            }

            var keys = new System.Collections.Generic.List<string>(tris.Keys);
            keys.Sort((a, b) => tris[b].CompareTo(tris[a]));
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < keys.Count && i < 14; i++)
            {
                text.Append(keys[i]).Append(' ').Append(draws[keys[i]]).Append("d/").Append(tris[keys[i]]).Append("t; ");
            }

            return text.ToString();
        }

        /// <summary>Live particles in every active system (weather, foam, mist, dust).</summary>
        private static int CountParticles()
        {
            int total = 0;
            foreach (ParticleSystem system in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (system.gameObject.activeInHierarchy)
                {
                    total += system.particleCount;
                }
            }

            return total;
        }

        private static void EstimateVisible(Camera camera, bool shadows, out long draws, out long triangles)
        {
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            draws = 0;
            triangles = 0;

            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    !GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                {
                    continue;
                }

                draws += renderer.sharedMaterials.Length;
                if (shadows && renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                {
                    draws++;
                }

                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                {
                    Mesh mesh = filter.sharedMesh;
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        triangles += mesh.GetIndexCount(i) / 3;
                    }
                }
                else if (renderer is ParticleSystemRenderer)
                {
                    triangles += 24;
                }
            }
        }

        /// <summary>Renders the next frame into a texture and writes it as a PNG.</summary>
        private static IEnumerator Capture(Camera camera, string path)
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 0f;

            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            yield return null;
            yield return null;

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = previousActive;

            camera.targetTexture = null;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
            Object.Destroy(target);

            Time.timeScale = previousScale;
        }
    }
}
