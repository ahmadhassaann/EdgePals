using System;
using UnityEngine;

namespace EdgePals.Audio
{
    /// <summary>Which volume a sound follows.</summary>
    public enum SoundCategory
    {
        Sfx = 0,
        Ui = 1,
        Voice = 2
    }

    /// <summary>
    /// One sound (P13): a few clip variations played in turn (round-robin, so no randomness and
    /// no allocation), a volume, a small pitch range, a priority, and a spam guard - at most
    /// <see cref="MaxPerWindow"/> plays every <see cref="WindowSeconds"/> (coins!).
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Audio/Sound", fileName = "Sound_New")]
    public sealed class SoundDefinition : ScriptableObject
    {
        [Tooltip("Variations, played in turn.")]
        [SerializeField]
        private AudioClip[] clips = new AudioClip[0];

        [Tooltip("Volume of this sound before the player's settings.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float volume = 0.8f;

        [Tooltip("Lowest pitch (a little variation keeps repeats lively).")]
        [SerializeField]
        [Range(0.5f, 2f)]
        private float pitchMin = 0.97f;

        [Tooltip("Highest pitch.")]
        [SerializeField]
        [Range(0.5f, 2f)]
        private float pitchMax = 1.03f;

        [Tooltip("Higher wins a voice when every source is busy.")]
        [SerializeField]
        [Range(0, 255)]
        private int priority = 128;

        [Tooltip("Spam guard: at most this many plays...")]
        [SerializeField]
        [Range(1, 16)]
        private int maxPerWindow = 2;

        [Tooltip("...in this many seconds (coins: 2 per 0.05 s).")]
        [SerializeField]
        [Range(0f, 1f)]
        private float windowSeconds = 0.05f;

        [Tooltip("Which volume setting it follows.")]
        [SerializeField]
        private SoundCategory category = SoundCategory.Sfx;

        // Runtime state (never saved): round-robin index and the spam window.
        [NonSerialized] private int _next;
        [NonSerialized] private float _windowStart = -100f;
        [NonSerialized] private int _windowCount;

        public float Volume => volume;
        public int Priority => priority;
        public SoundCategory Category => category;
        public int ClipCount => clips != null ? clips.Length : 0;

        public float Pitch(float roll)
        {
            return Mathf.Lerp(pitchMin, pitchMax, roll);
        }

        /// <summary>The next clip, or null if the spam guard says "not now". No allocation.</summary>
        public AudioClip Take(float now)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            if (now - _windowStart > windowSeconds)
            {
                _windowStart = now;
                _windowCount = 0;
            }

            if (_windowCount >= maxPerWindow)
            {
                return null;
            }

            _windowCount++;
            AudioClip clip = clips[_next % clips.Length];
            _next = (_next + 1) % clips.Length;
            return clip;
        }

        public void ResetRuntime()
        {
            _next = 0;
            _windowStart = -100f;
            _windowCount = 0;
        }

        public void EditorSetup(AudioClip[] variations, float baseVolume, float lowPitch, float highPitch, SoundCategory kind, int maxPlays = 2,
            float window = 0.05f, int soundPriority = 128)
        {
            clips = variations;
            volume = baseVolume;
            pitchMin = lowPitch;
            pitchMax = highPitch;
            category = kind;
            maxPerWindow = maxPlays;
            windowSeconds = window;
            priority = soundPriority;
        }
    }
}
