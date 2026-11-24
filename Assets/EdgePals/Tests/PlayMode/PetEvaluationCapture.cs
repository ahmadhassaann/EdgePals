using System.Collections;
using System.IO;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Pets;
using EdgePals.Player;
using EdgePals.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// Showcase photos of the four pets for review (P04): lined up on the Race01 track facing
    /// the camera, on the High tier (most fur), plus their victory dances.
    /// Explicit - never runs in the normal suite. Run it by name:
    /// -runTests -testPlatform PlayMode -testFilter PetShowcaseCapture
    /// </summary>
    [Explicit]
    [Category("Showcase")]
    public sealed class PetShowcaseCapture
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CapturePetLineup()
        {
#if UNITY_EDITOR
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<PetCatalog>("Assets/EdgePals/Data/Pets/PetCatalog.asset");
            Assert.IsNotNull(catalog, "Build the pets first.");

            DeviceTierService.ApplyQualityLevel(DeviceTier.High);
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));

            // Hide the racing field; the showcase pets stand on the start line instead.
            foreach (RaceParticipant participant in manager.Participants)
            {
                participant.gameObject.SetActive(false);
            }

            Camera camera = Camera.main;
            camera.GetComponent<RaceCameraFollow>().enabled = false;
            const float rowZ = 6f;

            var lineup = new GameObject[catalog.Pets.Count];
            for (int i = 0; i < catalog.Pets.Count; i++)
            {
                PetDefinition pet = catalog.Pets[i];
                GameObject instance = Object.Instantiate(pet.RivalPrefab,
                    new Vector3(-2.7f + i * 1.8f, 0f, rowZ), Quaternion.Euler(0f, 180f, 0f));
                // Showcase only: no racing, so the pet stays where it was placed (Start would snap it to a lane).
                instance.GetComponent<RunnerController>().enabled = false;
                instance.GetComponent<PetRigAnimator>().ForcedPose = PetPose.Idle;
                instance.GetComponent<PetFace>().Override = PetExpression.Neutral;
                lineup[i] = instance;
            }

            // Let springs and fur settle.
            for (int f = 0; f < 30; f++)
            {
                yield return null;
            }

            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.25f, rowZ - 4.6f), Quaternion.Euler(6f, 0f, 0f));
            camera.fieldOfView = 50f;
            yield return Capture(camera, Path.Combine(folder, "P04_Pets_Lineup.png"));

            // A portrait of each pet.
            for (int i = 0; i < lineup.Length; i++)
            {
                camera.transform.SetPositionAndRotation(new Vector3(-2.7f + i * 1.8f + 0.6f, 1.0f, rowZ - 2.0f), Quaternion.Euler(6f, -16f, 0f));
                camera.fieldOfView = 42f;
                yield return Capture(camera, Path.Combine(folder, "P04_Portrait_" + catalog.Pets[i].DisplayName + ".png"));
            }

            // Faces: close-up of each expression on the first pet.
            camera.transform.SetPositionAndRotation(new Vector3(-2.7f, 0.95f, rowZ - 1.9f), Quaternion.Euler(4f, 0f, 0f));
            camera.fieldOfView = 40f;
            PetFace face = lineup[0].GetComponent<PetFace>();
            foreach (PetExpression expression in new[] { PetExpression.Neutral, PetExpression.Happy, PetExpression.Oops, PetExpression.Celebrate })
            {
                face.Override = expression;
                yield return null;
                yield return Capture(camera, Path.Combine(folder, "P04_Face_" + expression + ".png"));
            }

            // Victory dances, mid-move, from a three-quarter view.
            for (int i = 0; i < lineup.Length; i++)
            {
                lineup[i].GetComponent<PetRigAnimator>().ForcedPose = PetPose.Dance;
                lineup[i].GetComponent<PetFace>().Override = PetExpression.Celebrate;
            }

            for (int f = 0; f < 25; f++)
            {
                yield return null;
            }

            camera.transform.SetPositionAndRotation(new Vector3(2.5f, 1.6f, rowZ - 4.2f), Quaternion.Euler(10f, -18f, 0f));
            camera.fieldOfView = 50f;
            yield return Capture(camera, Path.Combine(folder, "P04_Pets_Dance.png"));
#else
            Assert.Ignore("Editor only.");
            yield break;
#endif
        }

        private static IEnumerator Capture(Camera camera, string path)
        {
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            yield return null;
            yield return null;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            camera.targetTexture = null;

            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
            Object.Destroy(target);
        }
    }
}
