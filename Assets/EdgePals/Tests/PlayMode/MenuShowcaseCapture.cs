using System.Collections;
using System.IO;
using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Progression;
using EdgePals.Race;
using EdgePals.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P10 screenshots of every menu screen and the results at 1280x720 (16:9) and 1600x720
    /// (20:9 with a notch), into _TempPlanning/Screenshots/P10_*.png. Explicit - run by name.
    /// The menu canvas is switched to Screen Space - Camera for each shot so it renders into
    /// the capture texture.
    /// </summary>
    [Explicit]
    [Category("Showcase")]
    public sealed class MenuShowcaseCapture
    {
        [TearDown]
        public void TearDown()
        {
            RacePause.Clear();
            Time.timeScale = 1f;
            SafeAreaFitter.SimulatedSafeArea = default;
            ServiceLocator.Clear();
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator CaptureMenus()
        {
            ServiceLocator.Clear();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_TempPlanning", "Screenshots"));
            Directory.CreateDirectory(folder);
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            MenuRoot root = null;
            while ((root = Object.FindAnyObjectByType<MenuRoot>()) == null || root.Router.Top == null)
            {
                yield return null;
            }

            ScreenRouter router = root.Router;
            ProfileService profile = ProfileService.Ensure();
            profile.AddCoins(260);
            profile.Data.totalStars = 6;
            profile.Data.racesFinished = 1;
            profile.Commit();
            while (profile.TakeNewlyUnlocked() != null)
            {
            }

            yield return new WaitForSeconds(0.5f);
            yield return Both(router, folder, "P10_01_Main");

            router.Push("petselect", RaceIntent.GrandPrix);
            yield return new WaitForSeconds(0.6f);
            yield return Both(router, folder, "P10_02_PetSelect");
            ((PetSelectScreen)router.Top).Next();
            ((PetSelectScreen)router.Top).Next();
            yield return new WaitForSeconds(0.8f);
            yield return Both(router, folder, "P10_03_PetSelect_Locked");
            router.Back();

            router.Push("racesetup", RaceSetupScreen.Kind.Cups);
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_04_Cups");
            router.Back();
            router.Push("racesetup", RaceSetupScreen.Kind.Tracks);
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_05_Tracks");
            router.Back();

            router.Push("wardrobe");
            var wardrobe = (WardrobeScreen)router.Top;
            wardrobe.SelectTab(CosmeticSlot.Hat);
            wardrobe.SelectItem(CosmeticsService.Ensure().Catalog.Find("hat_party"));
            wardrobe.Act();
            wardrobe.SelectTab(CosmeticSlot.Neck);
            wardrobe.SelectItem(CosmeticsService.Ensure().Catalog.Find("neck_scarf"));
            wardrobe.Act();
            wardrobe.SelectTab(CosmeticSlot.Glasses);
            wardrobe.SelectItem(CosmeticsService.Ensure().Catalog.Find("glasses_star"));
            yield return new WaitForSeconds(0.6f);
            yield return Both(router, folder, "P10_06_Wardrobe");
            router.Back();

            router.Push("settings");
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_07_Settings");
            router.Push("howto");
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_08_HowTo");
            router.Back();
            router.Push("credits");
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_09_Credits");
            router.Back();
            router.Push("parentgate");
            var gate = (ParentGateScreen)router.Top;
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_10_ParentGate_Hold");
            gate.CompleteHold();
            gate.Type(4);
            yield return new WaitForSeconds(0.2f);
            yield return Both(router, folder, "P10_11_ParentGate_Question");
            router.Replace("parents");
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_12_ParentArea");
            router.Home();
            router.Find<MainMenuScreen>().Friends();
            yield return new WaitForSeconds(0.4f);
            yield return Both(router, folder, "P10_13_ComingSoon");
            router.Back();

            // A quick race for the results screen (the pet wears its new outfit on the podium).
            router.Find<MainMenuScreen>().QuickRace();
            ((PetSelectScreen)router.Top).Choose();
            ((RaceSetupScreen)router.Top).Go();
            float started = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != "Results" && Time.realtimeSinceStartup - started < 400f)
            {
                Time.timeScale = SceneManager.GetActiveScene().name == "Race01" ? 8f : 1f;
                yield return null;
            }

            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.8f);
            var results = Object.FindAnyObjectByType<ResultsScreen>();
            Assert.IsNotNull(results);
            yield return Both(results.transform, folder, "P10_14_Results");
        }

        private static IEnumerator Both(ScreenRouter router, string folder, string name)
        {
            yield return Both(router.transform, folder, name);
        }

        private static IEnumerator Both(Transform anyUnderCanvas, string folder, string name)
        {
            Canvas canvas = anyUnderCanvas.GetComponentInParent<Canvas>().rootCanvas;
            SafeAreaFitter.SimulatedSafeArea = default;
            yield return Capture(canvas, 1280, 720, Path.Combine(folder, name + "_16x9.png"));
            SafeAreaFitter.SimulatedSafeArea = new Rect(0.05f, 0f, 0.95f, 1f);
            yield return Capture(canvas, 1600, 720, Path.Combine(folder, name + "_20x9_notch.png"));
            SafeAreaFitter.SimulatedSafeArea = default;
        }

        internal static IEnumerator Capture(Canvas canvas, int width, int height, string path)
        {
            Camera camera = Camera.main;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            int mask = camera.cullingMask;
            camera.cullingMask |= 1 << 5;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.05f;
            foreach (SafeAreaFitter fitter in canvas.GetComponentsInChildren<SafeAreaFitter>())
            {
                fitter.Refresh();
            }

            yield return null;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.cullingMask = mask;
            camera.targetTexture = null;
            target.Release();
            Object.Destroy(target);
        }
    }
}
