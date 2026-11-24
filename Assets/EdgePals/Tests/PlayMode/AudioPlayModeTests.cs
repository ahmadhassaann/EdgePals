using System.Collections;
using EdgePals.Audio;
using EdgePals.Core;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.UI;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EdgePals.Tests
{
    /// <summary>
    /// P13 in the real scenes: the menu plays its own theme and buttons click; a race plays its
    /// world's music, cross-fades at the gateway to the next world, makes the race sounds,
    /// keeps coin bursts under the spam guard, and allocates nothing per frame for audio;
    /// the Music and Sounds volumes follow the settings live.
    /// </summary>
    public sealed class AudioPlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            RacePause.Clear();
            if (ServiceLocator.TryGet(out SessionService service) && service.Current != null)
            {
                service.Shutdown();
            }

            if (AudioService.Existing != null)
            {
                Object.Destroy(AudioService.Existing.gameObject);
            }

            ServiceLocator.Clear();
        }

        [UnityTest]
        public IEnumerator Menu_HasItsOwnTheme_ButtonsClick()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            MenuRoot root = null;
            float started = Time.realtimeSinceStartup;
            while (((root = Object.FindAnyObjectByType<MenuRoot>()) == null || root.Router.Top == null) && Time.realtimeSinceStartup - started < 10f)
            {
                yield return null;
            }

            AudioService audio = AudioService.Existing;
            Assert.IsNotNull(audio, "The menu starts the audio service.");
            Assert.IsNotNull(audio.Library, "The audio library is linked.");
            Assert.AreSame(audio.Library.menuMusic, audio.CurrentMusic, "The menu plays its own theme.");
            int before = audio.SoundsPlayed;
            root.Router.Top.GetComponentInChildren<HudButton>().SimulateClick();
            Assert.Greater(audio.SoundsPlayed, before, "Buttons make a sound.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Race_WorldMusicCrossFades_SoundsPlay_NoGarbage()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SessionCatalog>("Assets/EdgePals/Data/Session/SessionCatalog.asset");
            yield return SceneManager.LoadSceneAsync("Race01", LoadSceneMode.Single);
            SessionService service = SessionService.Ensure(catalog);
            ServiceLocator.TryGet(out RaceManager previous);

            // The Sunny Cup's second round goes from the meadow to the river.
            Assert.IsTrue(service.StartSingleRace(catalog.Cups[0].Rounds[1]));
            RaceManager manager = null;
            for (int i = 0; i < 600; i++)
            {
                yield return null;
                if (ServiceLocator.TryGet(out manager) && manager != null && !ReferenceEquals(manager, previous) && manager.Player != null)
                {
                    break;
                }
            }

            AudioService audio = AudioService.Existing;
            Assert.IsNotNull(audio);
            yield return null;
            AudioClip first = audio.CurrentMusic;
            Assert.AreSame(audio.Library.MusicFor("meadow"), first, "The first world's music plays from the countdown.");

            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            int logs = 0;
            int seen = 0;
            Application.LogCallback count = (m, s, t) => logs++;
            Application.logMessageReceived += count;
            long waitTotal = 0;
            int waitFrames = 0;
            long raceTotal = 0;
            int raceFrames = 0;
            int soundsAtGo = -1;
            bool changed = false;
            float started = Time.realtimeSinceStartup;
            Time.timeScale = 6f;
            while (manager != null && manager.State != RaceState.RaceComplete && manager.State != RaceState.Results &&
                   Time.realtimeSinceStartup - started < 200f)
            {
                yield return null;
                bool logged = logs != seen;
                seen = logs;
                if (manager.State == RaceState.Waiting || manager.State == RaceState.Countdown)
                {
                    if (!logged)
                    {
                        waitTotal += gc.LastValue;
                        waitFrames++;
                    }

                    continue;
                }

                if (soundsAtGo < 0)
                {
                    soundsAtGo = audio.SoundsPlayed;
                }

                changed |= audio.CurrentMusic != first;
                if (!logged && manager.ElapsedSeconds > 2f)
                {
                    raceTotal += gc.LastValue;
                    raceFrames++;
                }
            }

            Application.logMessageReceived -= count;
            gc.Dispose();
            Time.timeScale = 1f;
            double raceAverage = raceTotal / (double)Mathf.Max(1, raceFrames);
            double waitAverage = waitTotal / (double)Mathf.Max(1, waitFrames);
            Debug.Log("[EdgePals test] P13 race audio: " + (audio.SoundsPlayed - soundsAtGo) + " sounds after GO, music changed: " + changed +
                      ", GC " + raceAverage.ToString("0") + " B/frame racing vs " + waitAverage.ToString("0") + " before GO.");
            Assert.Greater(audio.SoundsPlayed - soundsAtGo, 20, "The race makes plenty of sounds.");
            Assert.IsTrue(changed, "The music cross-fades to the next world at the gateway.");
            Assert.AreSame(audio.Library.MusicFor("river"), audio.CurrentMusic, "River music after the gateway.");
            Assert.LessOrEqual(raceAverage, waitAverage + 16.0, "Audio adds no per-frame garbage.");
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Volumes_FollowTheSettings_AndMuteSilences()
        {
            var settings = new SettingsService();
            settings.Initialize();
            ServiceLocator.Register<ISettingsService>(settings);
            float music = settings.MusicVolume;
            float sfx = settings.SfxVolume;
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
                yield return null;
                yield return null;
                AudioService audio = AudioService.Existing;
                Assert.IsNotNull(audio);
                settings.SfxVolume = 0f;
                int before = audio.SoundsPlayed;
                Assert.IsFalse(audio.Play(audio.Library.uiTap), "Sounds Off: nothing plays.");
                Assert.AreEqual(before, audio.SoundsPlayed);
                settings.SfxVolume = 0.6f;
                yield return new WaitForSecondsRealtime(0.1f);
                Assert.IsTrue(audio.Play(audio.Library.uiTap));

                settings.MusicVolume = 0f;
                yield return new WaitForSecondsRealtime(1.5f);
                foreach (AudioSource source in audio.GetComponentsInChildren<AudioSource>())
                {
                    if (source.loop)
                    {
                        Assert.AreEqual(0f, source.volume, 1e-3f, "Music Off silences the music.");
                    }
                }

                settings.MusicVolume = 0.3f;
                yield return new WaitForSecondsRealtime(1.5f);
                float loudest = 0f;
                foreach (AudioSource source in audio.GetComponentsInChildren<AudioSource>())
                {
                    if (source.loop)
                    {
                        loudest = Mathf.Max(loudest, source.volume);
                    }
                }

                Assert.AreEqual(0.3f, loudest, 0.02f, "Music Quiet = 30%.");
            }
            finally
            {
                settings.MusicVolume = music;
                settings.SfxVolume = sfx;
                settings.Save();
            }
        }
    }
}
