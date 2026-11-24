using System.Collections;
using System.IO;
using EdgePals.Core;
using EdgePals.PowerUps;
using EdgePals.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P05 look-dev captures, saved to _TempPlanning/Screenshots/:
    ///   P05_Bubbles.png       - the five power-up bubbles in a row, close up;
    ///   P05_Zoomies.png       - the race camera during Zoomies + Bubble Shield (trail, speed lines, FOV);
    ///   P05_Magnet_Springs.png - Paw Magnet's arc and Spring Paws' coils from a side camera.
    ///
    /// Explicit - never runs in the normal suite. Run it by name:
    ///   -runTests -testPlatform PlayMode -testFilter PowerUpShowcaseCapture
    /// </summary>
    [Explicit]
    [Category("Showcase")]
    public sealed class PowerUpShowcaseCapture
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CapturePowerUps()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);

            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            Assert.IsTrue(ServiceLocator.TryGet(out RaceManager manager));
            Assert.IsTrue(ServiceLocator.TryGet(out EdgePals.Gameplay.RaceDirector director));

            float started = Time.realtimeSinceStartup;
            while (manager.State != RaceState.Racing && Time.realtimeSinceStartup - started < 30f)
            {
                yield return null;
            }

            yield return new WaitForSeconds(1.5f);
            var powers = manager.Player.GetComponent<PowerUpController>();
            Transform pet = manager.Player.transform;
            PowerUpCatalog catalog = powers.Catalog;

            // 1. Bubble lineup, beside the track ahead of the pet, from its own camera.
            Vector3 origin = pet.position + new Vector3(0f, 0f, 30f);
            var bubbles = new GameObject[catalog.PowerUps.Count];
            for (int i = 0; i < bubbles.Length; i++)
            {
                bubbles[i] = Object.Instantiate(director.PowerUpBubblePrefab,
                    origin + new Vector3((i - (bubbles.Length - 1) * 0.5f) * 1.7f, 1.1f, 0f), Quaternion.identity);
                bubbles[i].GetComponent<Collider>().enabled = false;
                bubbles[i].GetComponent<PowerUpBubble>().Configure(catalog.PowerUps[i]);
            }

            Camera side = CreateCamera(origin + new Vector3(0f, 1.6f, -5.2f), origin + new Vector3(0f, 1.1f, 0f), 50f);
            yield return Capture(side, Path.Combine(folder, "P05_Bubbles.png"));
            foreach (GameObject bubble in bubbles)
            {
                Object.Destroy(bubble);
            }

            // 2. Race camera during Zoomies with a shield on.
            powers.Collect(catalog.FindPowerUp(PowerUpEffect.BubbleShield));
            powers.Collect(catalog.FindPowerUp(PowerUpEffect.Zoomies));
            yield return new WaitForSeconds(0.8f);
            yield return Capture(Camera.main, Path.Combine(folder, "P05_Zoomies.png"));

            // 3. Magnet and springs from the side.
            yield return new WaitForSeconds(2.5f);
            powers.Collect(catalog.FindPowerUp(PowerUpEffect.PawMagnet));
            powers.AddCoins(powers.State.ChargeCoins);
            yield return new WaitForSeconds(0.5f);
            powers.Collect(catalog.FindPowerUp(PowerUpEffect.SpringPaws));
            yield return null;
            side.transform.position = pet.position + new Vector3(3.2f, 1.2f, 1.2f);
            side.transform.LookAt(pet.position + new Vector3(0f, 0.5f, 0.3f));
            yield return Capture(side, Path.Combine(folder, "P05_Magnet_Springs.png"));

            Object.Destroy(side.gameObject);
            Debug.Log("[EdgePals test] P05 power-up captures saved to " + folder);
        }

        private static Camera CreateCamera(Vector3 position, Vector3 lookAt, float fov)
        {
            var go = new GameObject("ShowcaseCamera");
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = fov;
            camera.enabled = false;
            go.transform.position = position;
            go.transform.LookAt(lookAt);
            return camera;
        }

        private static IEnumerator Capture(Camera camera, string path)
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 0f;
            bool wasEnabled = camera.enabled;
            camera.enabled = true;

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
            camera.enabled = wasEnabled;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
            Object.Destroy(target);

            Time.timeScale = previousScale;
        }
    }
}
