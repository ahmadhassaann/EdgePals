using System.Collections.Generic;
using System.IO;
using EdgePals.Audio;
using EdgePals.Session;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// P13 audio, from the approved CC0 downloads in _TempPlanning/Downloads/Audio: copies only
    /// the clips the game uses into Assets/ThirdParty/Audio/&lt;Pack&gt;/, sets mobile import
    /// settings (music: Vorbis, mono, streamed; effects: ADPCM, mono, decompressed on load),
    /// builds a SoundDefinition per sound and the AudioLibrary, and links it from the session
    /// catalog. Tools > EdgePals > Audio > Build Audio (part of Build Everything).
    /// </summary>
    public static class EdgePalsAudioContent
    {
        private const string Downloads = "_TempPlanning/Downloads/Audio";
        private const string ThirdParty = "Assets/ThirdParty/Audio";
        private const string DataFolder = "Assets/EdgePals/Data/Audio";
        public const string LibraryPath = DataFolder + "/AudioLibrary.asset";

        [MenuItem("Tools/EdgePals/Audio/Build Audio", priority = 95)]
        public static void BuildFromMenu()
        {
            BuildAll();
        }

        public static bool BuildAll()
        {
            if (!Directory.Exists(Downloads))
            {
                Debug.LogWarning("[EdgePals] No audio downloads in " + Downloads + "; audio stays as it is.");
                return false;
            }

            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(DataFolder);
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            // ----- Music (OpenGameArt, CC0) -----
            library.menuMusic = Music("HappyClappyLoop.wav", "OpenGameArt_HappyClappyLoop");
            library.resultsMusic = Music("jump.ogg", "OpenGameArt_Jump");
            library.defaultRaceMusic = Music("joyfully_loop_bpm170.ogg", "OpenGameArt_Joyfully");
            library.worldMusic = new List<WorldMusic>
            {
                new WorldMusic { worldId = "meadow", clip = library.defaultRaceMusic },
                new WorldMusic { worldId = "river", clip = Music("sunrise_over_water.mp3", "OpenGameArt_SunriseOverWater") },
                new WorldMusic { worldId = "snow", clip = Music("christmas_synths.ogg", "OpenGameArt_HappySynths") },
                new WorldMusic { worldId = "desert", clip = Music("desert_loop.mp3", "OpenGameArt_DesertLoop") },
                new WorldMusic { worldId = "volcano", clip = Music("Tropical.wav", "OpenGameArt_TropicalLoop") }
            };

            // ----- Jingles (Kenney Music Jingles, CC0) -----
            library.finishJingle = Sfx("x/Kenney_MusicJingles", "jingles_PIZZI03", "Kenney_MusicJingles");
            library.victoryJingle = Sfx("x/Kenney_MusicJingles", "jingles_SAX03", "Kenney_MusicJingles");
            library.cupJingle = Sfx("x/Kenney_MusicJingles", "jingles_STEEL07", "Kenney_MusicJingles");
            library.unlockJingle = Sfx("x/Kenney_MusicJingles", "jingles_NES05", "Kenney_MusicJingles");

            // ----- Race (Kenney Interface / Impact / Digital Audio, CC0) -----
            library.coin = Sound("Coin", 0.55f, 1f, 1.08f, SoundCategory.Sfx, 2, 0.05f, 140,
                Ui("glass_002"), Ui("glass_003"), Ui("glass_005"));
            library.star = Sound("Star", 0.7f, 1f, 1.04f, SoundCategory.Sfx, 2, 0.05f, 160, Ui("confirmation_002"));
            library.jump = Sound("Jump", 0.45f, 0.97f, 1.05f, SoundCategory.Sfx, 1, 0.1f, 120,
                Digital("phaseJump2"), Digital("phaseJump3"), Digital("phaseJump5"));
            library.land = Sound("Land", 0.4f, 0.95f, 1.05f, SoundCategory.Sfx, 1, 0.1f, 80,
                Impact("impactSoft_medium_000"), Impact("impactSoft_medium_001"), Impact("impactSoft_medium_002"));
            library.slide = Sound("Slide", 0.45f, 0.95f, 1.05f, SoundCategory.Sfx, 1, 0.1f, 110, Ui("scratch_001"), Ui("scratch_002"));
            library.laneSwish = Sound("LaneSwish", 0.3f, 0.95f, 1.08f, SoundCategory.Sfx, 1, 0.08f, 90, Ui("maximize_003"), Ui("maximize_007"));
            library.stumble = Sound("Stumble", 0.6f, 0.95f, 1.05f, SoundCategory.Sfx, 1, 0.2f, 170,
                Impact("impactSoft_heavy_000"), Impact("impactSoft_heavy_001"));
            string[] powerUps = { "powerUp2", "powerUp4", "powerUp6", "powerUp7", "powerUp9" };
            string[] powerUpNames = { "Zoomies", "Shield", "Magnet", "Springs", "DoubleCoins" };
            library.powerUpPickups = new SoundDefinition[powerUps.Length];
            for (int i = 0; i < powerUps.Length; i++)
            {
                library.powerUpPickups[i] = Sound("PowerUp_" + powerUpNames[i], 0.7f, 1f, 1f, SoundCategory.Sfx, 1, 0.1f, 180, Digital(powerUps[i]));
            }

            library.powerUpEnd = Sound("PowerUpEnd", 0.45f, 1f, 1f, SoundCategory.Sfx, 1, 0.2f, 120, Digital("phaserDown2"));
            library.shieldPop = Sound("ShieldPop", 0.6f, 0.97f, 1.03f, SoundCategory.Sfx, 1, 0.2f, 170, Impact("impactGlass_light_000"), Impact("impactGlass_light_001"));
            string[] signatures = { "powerUp8", "powerUp10", "powerUp11", "powerUp12" };
            string[] signatureNames = { "HappyBark", "CatDash", "SuperHop", "MiniZoomies" };
            library.signatures = new SoundDefinition[signatures.Length];
            for (int i = 0; i < signatures.Length; i++)
            {
                library.signatures[i] = Sound("Signature_" + signatureNames[i], 0.75f, 1f, 1f, SoundCategory.Sfx, 1, 0.2f, 190, Digital(signatures[i]));
            }

            library.countdownBeep = Sound("CountdownBeep", 0.7f, 1f, 1f, SoundCategory.Sfx, 1, 0.3f, 200, Ui("bong_001"));
            library.go = Sound("Go", 0.8f, 1f, 1f, SoundCategory.Sfx, 1, 0.3f, 210, Digital("highUp"));
            library.overtake = Sound("Overtake", 0.45f, 1f, 1f, SoundCategory.Sfx, 1, 0.5f, 130, Digital("twoTone1"));
            library.treasure = Sound("Treasure", 0.75f, 1f, 1f, SoundCategory.Sfx, 1, 0.2f, 200, Digital("threeTone1"));

            // ----- Menus -----
            library.uiTap = Sound("UiTap", 0.5f, 0.98f, 1.02f, SoundCategory.Ui, 2, 0.05f, 150, Ui("click_001"));
            library.uiBack = Sound("UiBack", 0.5f, 1f, 1f, SoundCategory.Ui, 1, 0.05f, 150, Ui("back_001"));
            library.uiBuy = Sound("UiBuy", 0.7f, 1f, 1f, SoundCategory.Ui, 1, 0.2f, 180, Ui("confirmation_001"));
            library.uiEquip = Sound("UiEquip", 0.6f, 1f, 1f, SoundCategory.Ui, 1, 0.1f, 160, Ui("select_004"));
            library.uiError = Sound("UiError", 0.5f, 1f, 1f, SoundCategory.Ui, 1, 0.2f, 160, Ui("error_004"));
            library.stickerPlace = Sound("StickerPlace", 0.6f, 0.95f, 1.08f, SoundCategory.Ui, 2, 0.05f, 160, Ui("drop_002"));
            library.gift = Sound("Gift", 0.7f, 1f, 1f, SoundCategory.Ui, 1, 0.3f, 180, Ui("maximize_005"));

            // ----- Pet voices (OpenGameArt, CC0; trimmed to single short calls) -----
            library.bark = Sound("VoiceBark", 0.55f, 1.15f, 1.3f, SoundCategory.Voice, 1, 0.4f, 150, Voices("bark_"));
            library.meow = Sound("VoiceMeow", 0.6f, 1f, 1.1f, SoundCategory.Voice, 1, 0.4f, 150, Voices("meow_"));
            library.squeak = Sound("VoiceSqueak", 0.5f, 1.05f, 1.2f, SoundCategory.Voice, 1, 0.4f, 150, Voices("squeak_"));

            EditorUtility.SetDirty(library);
            var sessions = AssetDatabase.LoadAssetAtPath<SessionCatalog>(EdgePalsSessionContent.CatalogPath);
            if (sessions != null)
            {
                sessions.EditorSetAudio(library);
                EditorUtility.SetDirty(sessions);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Audio built: " + CountClips(library) + " clips imported into " + ThirdParty + ".");
            return true;
        }

        // -----------------------------------------------------------------
        // Import helpers
        // -----------------------------------------------------------------

        private static AudioClip Ui(string name) => Sfx("x/Kenney_InterfaceSounds", name, "Kenney_InterfaceSounds");

        private static AudioClip Impact(string name) => Sfx("x/Kenney_ImpactSounds", name, "Kenney_ImpactSounds");

        private static AudioClip Digital(string name) => Sfx("x/Kenney_DigitalAudio", name, "Kenney_DigitalAudio");

        private static AudioClip[] Voices(string prefix)
        {
            var clips = new List<AudioClip>();
            string folder = Path.Combine(Downloads, "voices");
            if (Directory.Exists(folder))
            {
                var files = new List<string>(Directory.GetFiles(folder, prefix + "*.wav"));
                files.AddRange(Directory.GetFiles(folder, prefix + "*.mp3"));
                files.Sort();
                foreach (string file in files)
                {
                    AudioClip clip = Import(file, "OpenGameArt_PetVoices", Path.GetFileName(file), false);
                    if (clip != null)
                    {
                        clips.Add(clip);
                    }
                }
            }

            return clips.ToArray();
        }

        /// <summary>A Kenney clip found anywhere under its extracted pack folder.</summary>
        private static AudioClip Sfx(string packFolder, string name, string pack)
        {
            string root = Path.Combine(Downloads, packFolder);
            string[] found = Directory.Exists(root) ? Directory.GetFiles(root, name + ".ogg", SearchOption.AllDirectories) : new string[0];
            if (found.Length == 0)
            {
                Debug.LogWarning("[EdgePals] Audio clip not found: " + packFolder + "/" + name);
                return null;
            }

            return Import(found[0], pack, name + ".ogg", false);
        }

        private static AudioClip Music(string file, string pack)
        {
            string source = Path.Combine(Downloads, file);
            if (!File.Exists(source))
            {
                Debug.LogWarning("[EdgePals] Music not downloaded yet: " + file);
                return null;
            }

            return Import(source, pack, file, true);
        }

        private static AudioClip Import(string source, string pack, string fileName, bool music)
        {
            string folder = ThirdParty + "/" + pack;
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(folder);
            string target = folder + "/" + fileName.Replace(' ', '_');
            if (!File.Exists(target))
            {
                File.Copy(source, target);
                AssetDatabase.ImportAsset(target);
            }

            var importer = (AudioImporter)AssetImporter.GetAtPath(target);
            if (importer != null)
            {
                importer.forceToMono = true;
                importer.loadInBackground = music;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                if (music)
                {
                    settings.loadType = AudioClipLoadType.Streaming;
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    settings.quality = 0.4f;
                    settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                    settings.sampleRateOverride = 32000;
                    settings.preloadAudioData = false;
                }
                else
                {
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.ADPCM;
                    settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                    settings.sampleRateOverride = 22050;
                    settings.preloadAudioData = true;
                }

                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(target);
        }

        private static SoundDefinition Sound(string name, float volume, float pitchMin, float pitchMax, SoundCategory category, int maxPlays,
            float window, int priority, params AudioClip[] clips)
        {
            string path = DataFolder + "/Sound_" + name + ".asset";
            var sound = AssetDatabase.LoadAssetAtPath<SoundDefinition>(path);
            if (sound == null)
            {
                sound = ScriptableObject.CreateInstance<SoundDefinition>();
                AssetDatabase.CreateAsset(sound, path);
            }

            var valid = new List<AudioClip>();
            foreach (AudioClip clip in clips)
            {
                if (clip != null)
                {
                    valid.Add(clip);
                }
            }

            sound.EditorSetup(valid.ToArray(), volume, pitchMin, pitchMax, category, maxPlays, window, priority);
            EditorUtility.SetDirty(sound);
            return sound;
        }

        private static int CountClips(AudioLibrary library)
        {
            var guids = AssetDatabase.FindAssets("t:AudioClip", new[] { ThirdParty });
            return guids.Length;
        }
    }
}
