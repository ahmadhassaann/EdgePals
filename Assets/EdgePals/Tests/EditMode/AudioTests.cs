using System.IO;
using EdgePals.Audio;
using EdgePals.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P13 without playing anything: the spam guard and round-robin variation, the volume
    /// steps, every sound in the library has clips, mobile import settings, the audio budget,
    /// and every pack recorded in LICENSES.md.
    /// </summary>
    public sealed class AudioTests
    {
        private const string LibraryPath = "Assets/EdgePals/Data/Audio/AudioLibrary.asset";

        [Test]
        public void SpamGuard_LimitsPlaysPerWindow_AndVariationsTakeTurns()
        {
            var sound = ScriptableObject.CreateInstance<SoundDefinition>();
            var a = AudioClip.Create("a", 100, 1, 22050, false);
            var b = AudioClip.Create("b", 100, 1, 22050, false);
            sound.EditorSetup(new[] { a, b }, 1f, 1f, 1f, SoundCategory.Sfx, 2, 0.05f);
            Assert.AreSame(a, sound.Take(10f));
            Assert.AreSame(b, sound.Take(10.01f));
            Assert.IsNull(sound.Take(10.02f), "A third coin inside 50 ms is skipped (no clipping).");
            Assert.AreSame(a, sound.Take(10.1f), "A new window plays again, next variation.");
            Object.DestroyImmediate(sound);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        [Test]
        public void VolumeSteps_GoLoudMediumQuietOff_AndRoundAgain()
        {
            Assert.AreEqual(0.6f, SettingsScreen.NextLevel(1f), 1e-4f);
            Assert.AreEqual(0.3f, SettingsScreen.NextLevel(0.6f), 1e-4f);
            Assert.AreEqual(0f, SettingsScreen.NextLevel(0.3f), 1e-4f);
            Assert.AreEqual(1f, SettingsScreen.NextLevel(0f), 1e-4f, "Off goes back to Loud.");
            Assert.AreEqual(0.3f, SettingsScreen.NextLevel(0.7f), 1e-4f, "An old 0.7 setting steps on sensibly.");
        }

        [Test]
        public void Library_EverySoundHasClips_EveryWorldHasMusic()
        {
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            Assert.IsNotNull(library, "Build the audio first (Tools > EdgePals > Audio > Build Audio).");
            Assert.IsNotNull(library.menuMusic, "Menu theme");
            Assert.IsNotNull(library.resultsMusic, "Results music");
            foreach (string world in new[] { "meadow", "river", "snow", "desert", "volcano" })
            {
                Assert.IsNotNull(library.MusicFor(world), world + " music");
            }

            Assert.AreEqual(5, new System.Collections.Generic.HashSet<AudioClip>(new[]
            {
                library.MusicFor("meadow"), library.MusicFor("river"), library.MusicFor("snow"), library.MusicFor("desert"), library.MusicFor("volcano")
            }).Count, "Every world sounds different.");

            foreach (AudioClip jingle in new[] { library.finishJingle, library.victoryJingle, library.cupJingle, library.unlockJingle })
            {
                Assert.IsNotNull(jingle);
            }

            SoundDefinition[] sounds =
            {
                library.coin, library.star, library.jump, library.land, library.slide, library.laneSwish, library.stumble, library.powerUpEnd,
                library.shieldPop, library.countdownBeep, library.go, library.overtake, library.treasure, library.uiTap, library.uiBack,
                library.uiBuy, library.uiEquip, library.uiError, library.stickerPlace, library.gift, library.bark, library.meow, library.squeak
            };
            foreach (SoundDefinition sound in sounds)
            {
                Assert.IsNotNull(sound);
                Assert.Greater(sound.ClipCount, 0, sound.name + " has no clip.");
            }

            Assert.AreEqual(5, library.powerUpPickups.Length, "One pickup sound per power-up.");
            Assert.AreEqual(4, library.signatures.Length, "One sound per signature move.");
            foreach (SoundDefinition sound in library.powerUpPickups)
            {
                Assert.Greater(sound.ClipCount, 0);
            }

            foreach (SoundDefinition sound in library.signatures)
            {
                Assert.Greater(sound.ClipCount, 0);
            }
        }

        [Test]
        public void ImportSettings_MobileFriendly_AndBudgetReported()
        {
            long musicBytes = 0;
            long sfxBytes = 0;
            int clips = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/ThirdParty/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                Assert.IsTrue(importer.forceToMono, path + " should be mono.");
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (settings.loadType == AudioClipLoadType.Streaming)
                {
                    Assert.AreEqual(AudioCompressionFormat.Vorbis, settings.compressionFormat, path);
                    // Vorbis at quality 0.4, mono 32 kHz: about 64 kbit/s.
                    musicBytes += (long)(clip.length * 64000 / 8);
                }
                else
                {
                    Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, settings.loadType, path);
                    // ADPCM, 4 bits per sample at 22.05 kHz mono.
                    sfxBytes += (long)(clip.length * 22050 / 2);
                }

                clips++;
            }

            double total = (musicBytes + sfxBytes) / 1048576.0;
            Debug.Log("[EdgePals test] P13 audio estimate in build: " + clips + " clips, music " + (musicBytes / 1048576.0).ToString("0.0") +
                      " MB + effects " + (sfxBytes / 1048576.0).ToString("0.00") + " MB = " + total.ToString("0.0") + " MB.");
            Assert.Greater(clips, 40);
            Assert.LessOrEqual(total, 15.0, "Audio stays within 15 MB in the build.");
        }

        [Test]
        public void Licences_EveryAudioPackIsRecorded()
        {
            string licences = File.ReadAllText("Assets/ThirdParty/LICENSES.md");
            foreach (string folder in Directory.GetDirectories("Assets/ThirdParty/Audio"))
            {
                string pack = Path.GetFileName(folder);
                StringAssert.Contains(pack, licences, pack + " is missing from LICENSES.md.");
            }
        }
    }
}
