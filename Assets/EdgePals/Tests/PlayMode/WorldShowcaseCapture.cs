using System.Collections;
using System.Collections.Generic;
using System.IO;
using EdgePals.Core;
using EdgePals.Gameplay;
using EdgePals.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P06 look-dev captures of Race01 (Sunny Splash), saved to _TempPlanning/Screenshots/:
    /// the meadow, both gateways half way through the blend, the river, and the waterfall curtain.
    ///
    /// Explicit - never runs in the normal suite. Run it by name:
    ///   -runTests -testPlatform PlayMode -testFilter WorldShowcaseCapture
    /// </summary>
    [Explicit]
    [Category("Showcase")]
    public sealed class WorldShowcaseCapture
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureWorlds()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);

            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceDirector director));

            for (int i = 0; i < 10 && director.Plan == null; i++)
            {
                yield return null;
            }

            TrackPlan plan = director.Plan;
            Assert.IsNotNull(plan);
            Assert.AreEqual(2, plan.WorldTransitions.Count, "Race01 should play the two-gateway Sunny Splash track.");

            // Shots are taken when the player's pet reaches each distance. The camera sits a few
            // metres behind the pet, so a gateway shot is taken a little past the gateway's middle.
            var shots = new List<(float distance, string name)>
            {
                (150f, "P06_1_Meadow"),
                (plan.WorldTransitions[0].StartDistance - 2f, "P06_2a_Bridge_Approach"),
                (plan.WorldTransitions[1].StartDistance - 2f, "P06_5a_FlowerGate_Approach"),
                (plan.WorldTransitions[0].MidDistance + 4f, "P06_2_Gateway_Bridge"),
                (plan.WorldTransitions[0].EndDistance + 90f, "P06_3_River"),
            };

            for (int i = 0; i < plan.Segments.Count; i++)
            {
                if (plan.Segments[i].HasSignature)
                {
                    shots.Add((plan.Segments[i].StartDistance + 14f, "P06_4_Waterfall_Curtain"));
                }
            }

            shots.Add((plan.WorldTransitions[1].MidDistance + 4f, "P06_5_Gateway_FlowerGate"));
            shots.Add((plan.WorldTransitions[1].EndDistance + 60f, "P06_6_Meadow_Again"));
            shots.Sort((a, b) => a.distance.CompareTo(b.distance));

            Time.timeScale = 3f;
            float started = Time.realtimeSinceStartup;
            int next = 0;
            while (next < shots.Count && Time.realtimeSinceStartup - started < 240f)
            {
                yield return null;
                if (manager.Player != null && manager.Player.DistanceTravelled >= shots[next].distance)
                {
                    yield return Capture(Camera.main, Path.Combine(folder, shots[next].name + ".png"));
                    next++;
                }
            }

            Debug.Log("[EdgePals test] P06 world captures: " + next + " of " + shots.Count + " saved to " + folder);
            Assert.AreEqual(shots.Count, next, "Not every world shot was reached.");
        }

        /// <summary>
        /// P07: the Grand Tour through all five worlds - each world mid-leg, and each gateway on
        /// the approach and half way through its blend. Saved as P07_*.png.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureGrandTour()
        {
#if UNITY_EDITOR
            var track = UnityEditor.AssetDatabase.LoadAssetAtPath<EdgePals.Data.TrackDefinition>("Assets/EdgePals/Data/Tracks/Track_GrandTour_01.asset");
            Assert.IsNotNull(track, "Build the world content first.");
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);

            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> swap = (scene, mode) =>
            {
                if (ServiceLocator.TryGet(out RaceDirector d))
                {
                    d.SetTrack(track);
                }
            };
            SceneManager.sceneLoaded += swap;
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SceneManager.sceneLoaded -= swap;

            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out RaceDirector director));
            for (int i = 0; i < 10 && director.Plan == null; i++)
            {
                yield return null;
            }

            TrackPlan plan = director.Plan;
            Assert.AreEqual(4, plan.WorldTransitions.Count, "The Grand Tour has four gateways.");

            var shots = new List<(float distance, string name)> { (120f, "P07_0_Meadow") };
            for (int i = 0; i < plan.WorldTransitions.Count; i++)
            {
                WorldTransition t = plan.WorldTransitions[i];
                string to = t.To != null ? t.To.WorldId : "world";
                shots.Add((t.StartDistance - 2f, "P07_" + (i + 1) + "a_Gateway_To_" + to));
                shots.Add((t.MidDistance + 4f, "P07_" + (i + 1) + "b_Blend_To_" + to));
                shots.Add((t.EndDistance + 140f, "P07_" + (i + 1) + "c_" + to));
            }

            shots.Sort((a, b) => a.distance.CompareTo(b.distance));
            Time.timeScale = 3f;
            float started = Time.realtimeSinceStartup;
            int next = 0;
            while (next < shots.Count && Time.realtimeSinceStartup - started < 300f)
            {
                yield return null;
                if (manager.Player != null && manager.Player.DistanceTravelled >= shots[next].distance)
                {
                    yield return Capture(Camera.main, Path.Combine(folder, shots[next].name + ".png"));
                    next++;
                }
            }

            Debug.Log("[EdgePals test] P07 Grand Tour captures: " + next + " of " + shots.Count + " saved to " + folder);
            Assert.AreEqual(shots.Count, next, "Not every Grand Tour shot was reached.");
#else
            yield break;
#endif
        }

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
