using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Race;
using EdgePals.Session;
using EdgePals.UI;
using EdgePals.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EdgePals.Audio
{
    /// <summary>
    /// All of EdgePals' sound (P13), on one persistent object. Music on two sources that
    /// cross-fade; jingles on their own source, with the music ducking under them; a pool of
    /// SFX sources (UI ones keep playing in the pause menu). Volumes come from the player's
    /// settings (Music, Sounds) and change live.
    ///
    /// Nothing in gameplay plays a clip: the race's sounds come from <see cref="RaceAudio"/>,
    /// which listens to the race events; menus raise <see cref="SoundCues"/> and every
    /// <see cref="HudButton"/> click is heard through <see cref="HudButton.AnyClicked"/>.
    ///
    /// Unity has no supported way to build an AudioMixer asset from code, so the three groups
    /// (Music, SFX, UI) and the ducking "snapshot" are done here as volume multipliers - the
    /// same effect, and one less asset to keep in step.
    /// No allocation while playing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioService : MonoBehaviour
    {
        private const int SfxVoices = 10;
        private const float DuckLevel = 0.3f;
        private const float DuckSpeed = 4f;

        private static AudioService _instance;

        private AudioLibrary _library;
        private ISettingsService _settings;
        private readonly AudioSource[] _music = new AudioSource[2];
        private readonly float[] _musicFade = new float[2];
        private readonly float[] _musicTarget = new float[2];
        private AudioSource _jingle;
        private readonly AudioSource[] _sfx = new AudioSource[SfxVoices];
        private readonly float[] _sfxBaseVolume = new float[SfxVoices];
        private readonly SoundCategory[] _sfxCategory = new SoundCategory[SfxVoices];
        private int _activeMusic;
        private float _fadeSpeed = 1f;
        private float _duck = 1f;
        private float _duckUntil;
        private float _musicPitch = 1f;
        private float _musicPitchTarget = 1f;
        private SeededRandom _random = new SeededRandom(1313);
        private RaceManager _boundRace;

        public AudioLibrary Library => _library;

        /// <summary>The track that is (or is fading) in.</summary>
        public AudioClip CurrentMusic => _music[_activeMusic] != null ? _music[_activeMusic].clip : null;

        /// <summary>Sounds started so far (tests).</summary>
        public int SoundsPlayed { get; private set; }

        public static AudioService Existing => _instance;

        /// <summary>The service (created once, kept across scenes). Null library = silent but harmless.</summary>
        public static AudioService Ensure(AudioLibrary library)
        {
            if (_instance == null)
            {
                var go = new GameObject("[Audio]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<AudioService>();
                _instance.Build();
            }

            if (_instance._library == null && library != null)
            {
                _instance._library = library;
                _instance.HandleScene(SceneManager.GetActiveScene());
            }

            return _instance;
        }

        private void Build()
        {
            for (int i = 0; i < 2; i++)
            {
                _music[i] = NewSource("Music" + i, true);
                _music[i].loop = true;
                _music[i].priority = 0;
            }

            _jingle = NewSource("Jingle", true);
            _jingle.priority = 1;
            for (int i = 0; i < SfxVoices; i++)
            {
                _sfx[i] = NewSource("Sfx" + i, false);
            }

            ServiceLocator.Register(this);
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HudButton.AnyClicked += HandleButton;
            SoundCues.Raised += HandleCue;
            SoundCues.PetVoice += HandlePetVoice;
            BindSettings();
        }

        private AudioSource NewSource(string name, bool ignorePause)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = ignorePause;
            return source;
        }

        private void OnDestroy()
        {
            if (_instance != this)
            {
                return;
            }

            _instance = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            HudButton.AnyClicked -= HandleButton;
            SoundCues.Raised -= HandleCue;
            SoundCues.PetVoice -= HandlePetVoice;
            if (_settings != null)
            {
                _settings.SettingsChanged -= ApplyVolumes;
            }

            if (ServiceLocator.TryGet(out AudioService registered) && ReferenceEquals(registered, this))
            {
                ServiceLocator.Unregister<AudioService>();
            }
        }

        private void BindSettings()
        {
            if (_settings == null && ServiceLocator.TryGet(out _settings))
            {
                _settings.SettingsChanged += ApplyVolumes;
            }
        }

        private float MusicVolume => _settings != null ? _settings.MusicVolume : 0.7f;

        private float SfxVolume => _settings != null ? _settings.SfxVolume : 1f;

        private void ApplyVolumes()
        {
            for (int i = 0; i < SfxVoices; i++)
            {
                if (_sfx[i].isPlaying)
                {
                    _sfx[i].volume = _sfxBaseVolume[i] * SfxVolume;
                }
            }
        }

        // -----------------------------------------------------------------
        // Music
        // -----------------------------------------------------------------

        /// <summary>Cross-fades to <paramref name="clip"/> over <paramref name="seconds"/> (same clip: nothing).</summary>
        public void PlayMusic(AudioClip clip, float seconds = 1.2f)
        {
            if (clip == null || _music[_activeMusic].clip == clip && _musicTarget[_activeMusic] > 0f)
            {
                return;
            }

            int next = 1 - _activeMusic;
            AudioSource incoming = _music[next];
            incoming.clip = clip;
            incoming.time = 0f;
            incoming.Play();
            _musicFade[next] = 0f;
            _musicTarget[next] = 1f;
            _musicTarget[_activeMusic] = 0f;
            _activeMusic = next;
            _fadeSpeed = 1f / Mathf.Max(0.05f, seconds);
        }

        /// <summary>Zoomies: the music speeds up a touch (+3%).</summary>
        public void SetMusicPitch(float pitch)
        {
            _musicPitchTarget = pitch;
        }

        /// <summary>A short tune over the music (the music ducks until it ends).</summary>
        public void PlayJingle(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            _jingle.clip = clip;
            _jingle.volume = 0.9f * SfxVolume;
            _jingle.Play();
            _duckUntil = Time.unscaledTime + clip.length + 0.2f;
        }

        // -----------------------------------------------------------------
        // Sound effects
        // -----------------------------------------------------------------

        /// <summary>Plays a sound (spam guard, round-robin variation, small pitch range). False if skipped.</summary>
        public bool Play(SoundDefinition sound, float pitchScale = 1f)
        {
            if (sound == null || SfxVolume <= 0f)
            {
                return false;
            }

            AudioClip clip = sound.Take(Time.unscaledTime);
            if (clip == null)
            {
                return false;
            }

            int voice = PickVoice(sound.Priority);
            if (voice < 0)
            {
                return false;
            }

            AudioSource source = _sfx[voice];
            source.Stop();
            source.clip = clip;
            source.priority = 255 - sound.Priority;
            source.pitch = sound.Pitch(_random.NextFloat()) * pitchScale;
            source.ignoreListenerPause = sound.Category == SoundCategory.Ui;
            _sfxBaseVolume[voice] = sound.Volume;
            _sfxCategory[voice] = sound.Category;
            source.volume = sound.Volume * SfxVolume;
            source.Play();
            SoundsPlayed++;
            return true;
        }

        /// <summary>A free source, else the quietest-priority one that is no more important than this sound.</summary>
        private int PickVoice(int priority)
        {
            int steal = -1;
            int lowest = int.MaxValue;
            for (int i = 0; i < SfxVoices; i++)
            {
                if (!_sfx[i].isPlaying)
                {
                    return i;
                }

                int p = 255 - _sfx[i].priority;
                if (p <= priority && p < lowest)
                {
                    lowest = p;
                    steal = i;
                }
            }

            return steal;
        }

        public void PlayPetVoice(PetSpecies species, float pitchScale = 1f)
        {
            if (_library == null)
            {
                return;
            }

            Play(species == PetSpecies.Cat ? _library.meow : species == PetSpecies.Bunny ? _library.squeak : _library.bark, pitchScale);
        }

        // -----------------------------------------------------------------
        // Menus and scenes
        // -----------------------------------------------------------------

        private void HandleButton(HudButton button)
        {
            if (_library != null)
            {
                Play(button.name == "Back" ? _library.uiBack : _library.uiTap);
            }
        }

        private void HandleCue(SoundCue cue)
        {
            if (_library == null)
            {
                return;
            }

            switch (cue)
            {
                case SoundCue.Buy: Play(_library.uiBuy); break;
                case SoundCue.Equip: Play(_library.uiEquip); break;
                case SoundCue.Error: Play(_library.uiError); break;
                case SoundCue.StickerPlace: Play(_library.stickerPlace); break;
                case SoundCue.Gift: Play(_library.gift); break;
                case SoundCue.Celebrate: PlayJingle(_library.unlockJingle); break;
            }
        }

        private void HandlePetVoice(string petId)
        {
            PetDefinition pet = EdgePals.Progression.ProfileService.Ensure().Pets?.Find(petId);
            if (pet != null)
            {
                PlayPetVoice(pet.Species, pet.PetId == "pepper" ? 1.15f : 1f);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindSettings();
            HandleScene(scene);
        }

        private void HandleScene(Scene scene)
        {
            if (_library == null)
            {
                return;
            }

            _musicPitchTarget = 1f;
            if (scene.name == SceneCatalog.MainMenu)
            {
                PlayMusic(_library.menuMusic);
            }
            else if (scene.name == SceneCatalog.Results)
            {
                PlayMusic(_library.resultsMusic);
                PlayResultsJingle();
            }
            else if (ServiceLocator.TryGet(out RaceManager race) && race != null && !ReferenceEquals(race, _boundRace))
            {
                _boundRace = race;
                var listener = new GameObject("[RaceAudio]");
                SceneManager.MoveGameObjectToScene(listener, scene);
                listener.AddComponent<RaceAudio>().Bind(this, race);
            }
        }

        /// <summary>Cup podium tune at the end of a cup; a victory tune for a win.</summary>
        private void PlayResultsJingle()
        {
            if (!ServiceLocator.TryGet(out SessionService sessions))
            {
                return;
            }

            RaceSession session = sessions.Current ?? sessions.Last;
            if (session == null || session.RoundResults.Count == 0)
            {
                return;
            }

            if (session.Mode == GameModeType.Cup && session.IsComplete)
            {
                PlayJingle(_library.cupJingle);
            }
            else if (session.RoundResults[session.RoundResults.Count - 1].PlayerPosition == 1)
            {
                PlayJingle(_library.victoryJingle);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float duckTarget = Time.unscaledTime < _duckUntil ? DuckLevel : 1f;
            _duck = Mathf.MoveTowards(_duck, duckTarget, DuckSpeed * dt);
            _musicPitch = Mathf.MoveTowards(_musicPitch, _musicPitchTarget, 0.1f * dt);
            float musicVolume = MusicVolume * _duck;
            for (int i = 0; i < 2; i++)
            {
                AudioSource source = _music[i];
                _musicFade[i] = Mathf.MoveTowards(_musicFade[i], _musicTarget[i], _fadeSpeed * dt);
                source.volume = _musicFade[i] * musicVolume;
                source.pitch = _musicPitch;
                if (_musicFade[i] <= 0f && _musicTarget[i] <= 0f && source.isPlaying)
                {
                    source.Stop();
                }
            }
        }
    }
}
