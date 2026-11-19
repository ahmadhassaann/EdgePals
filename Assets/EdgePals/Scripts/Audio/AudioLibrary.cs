using System;
using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Audio
{
    /// <summary>A world's music.</summary>
    [Serializable]
    public sealed class WorldMusic
    {
        [Tooltip("World id (meadow, river, snow, desert, volcano).")]
        public string worldId = string.Empty;

        [Tooltip("Looping track for that world.")]
        public AudioClip clip;
    }

    /// <summary>
    /// Every sound and track in the game (P13), as data. The <see cref="AudioService"/> plays
    /// from here when race and menu events happen; nothing else references clips.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Audio/Audio Library", fileName = "AudioLibrary")]
    public sealed class AudioLibrary : ScriptableObject
    {
        [Header("Music (looping, streamed)")]
        [Tooltip("Main menu theme.")] public AudioClip menuMusic;
        [Tooltip("Results screen loop.")] public AudioClip resultsMusic;
        [Tooltip("Used for a world with no track of its own.")] public AudioClip defaultRaceMusic;
        [Tooltip("One track per world; cross-faded at gateways.")] public List<WorldMusic> worldMusic = new List<WorldMusic>();

        [Header("Jingles (music ducks under them)")]
        [Tooltip("Crossing the line.")] public AudioClip finishJingle;
        [Tooltip("Winning a race (1st).")] public AudioClip victoryJingle;
        [Tooltip("Cup podium.")] public AudioClip cupJingle;
        [Tooltip("Unlocks, level-ups, finished album pages.")] public AudioClip unlockJingle;

        [Header("Race")]
        [Tooltip("Paw coin.")] public SoundDefinition coin;
        [Tooltip("Star.")] public SoundDefinition star;
        [Tooltip("Jump.")] public SoundDefinition jump;
        [Tooltip("Landing.")] public SoundDefinition land;
        [Tooltip("Slide.")] public SoundDefinition slide;
        [Tooltip("Lane change swish.")] public SoundDefinition laneSwish;
        [Tooltip("Stumble bump (the pet's voice adds the 'oof').")] public SoundDefinition stumble;
        [Tooltip("Power-up pickups, by power-up catalog index.")] public SoundDefinition[] powerUpPickups = new SoundDefinition[0];
        [Tooltip("A power-up running out.")] public SoundDefinition powerUpEnd;
        [Tooltip("Shield bubble popping.")] public SoundDefinition shieldPop;
        [Tooltip("Signature moves, by signature catalog index.")] public SoundDefinition[] signatures = new SoundDefinition[0];
        [Tooltip("3, 2, 1.")] public SoundDefinition countdownBeep;
        [Tooltip("GO!")] public SoundDefinition go;
        [Tooltip("The child's pet moves up a place.")] public SoundDefinition overtake;
        [Tooltip("Golden paw or hunt letter.")] public SoundDefinition treasure;

        [Header("Menus")]
        [Tooltip("Any button.")] public SoundDefinition uiTap;
        [Tooltip("Back buttons.")] public SoundDefinition uiBack;
        [Tooltip("Bought a wardrobe item.")] public SoundDefinition uiBuy;
        [Tooltip("Put an item on.")] public SoundDefinition uiEquip;
        [Tooltip("Not possible (not enough coins, locked).")] public SoundDefinition uiError;
        [Tooltip("A sticker stuck into the album.")] public SoundDefinition stickerPlace;
        [Tooltip("Daily gift opened.")] public SoundDefinition gift;

        [Header("Pet voices (short and cute)")]
        [Tooltip("Puppies.")] public SoundDefinition bark;
        [Tooltip("Cats.")] public SoundDefinition meow;
        [Tooltip("Bunnies.")] public SoundDefinition squeak;

        public AudioClip MusicFor(string worldId)
        {
            for (int i = 0; i < worldMusic.Count; i++)
            {
                if (worldMusic[i] != null && worldMusic[i].worldId == worldId && worldMusic[i].clip != null)
                {
                    return worldMusic[i].clip;
                }
            }

            return defaultRaceMusic;
        }
    }
}
