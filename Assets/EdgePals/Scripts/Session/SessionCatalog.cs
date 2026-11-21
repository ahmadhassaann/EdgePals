using System.Collections.Generic;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Session
{
    /// <summary>
    /// Everything the session layer can start: the game modes, the five Grand Prix cups, the
    /// Single Race track list, the Endless track, and the AI profile per difficulty. Referenced
    /// by the GameConfig (bootstrap) and by the race scene's RaceSessionBinder.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Session/Session Catalog", fileName = "SessionCatalog")]
    public sealed class SessionCatalog : ScriptableObject
    {
        [Tooltip("Cup, Single Race and Endless, in menu order.")]
        [SerializeField]
        private List<GameModeDefinition> modes = new List<GameModeDefinition>();

        [Tooltip("The Grand Prix cups, in unlock order.")]
        [SerializeField]
        private List<CupDefinition> cups = new List<CupDefinition>();

        [Tooltip("Every track for Single Race.")]
        [SerializeField]
        private TrackCatalog tracks;

        [Tooltip("The default Single Race track.")]
        [SerializeField]
        private TrackDefinition defaultSingleTrack;

        [Tooltip("The Endless Adventure track (world rotation and ramp settings).")]
        [SerializeField]
        private TrackDefinition endlessTrack;

        [Tooltip("Rival profiles for Easy, Normal and Skilled, in that order.")]
        [SerializeField]
        private AiProfile[] aiProfiles = new AiProfile[3];

        [Tooltip("P12 progression: rewards, unlocks, missions, sticker album, daily gifts, pet levels.")]
        [SerializeField]
        private EdgePals.Progression.ProgressionConfig progression;

        [Tooltip("P13: every sound and music track.")]
        [SerializeField]
        private EdgePals.Audio.AudioLibrary audio;

        [Tooltip("P15: Puppy School, the tutorial's short Meadow track (not listed in Single Race).")]
        [SerializeField]
        private TrackDefinition tutorialTrack;

        public TrackDefinition TutorialTrack => tutorialTrack;

        public IReadOnlyList<GameModeDefinition> Modes => modes;
        public IReadOnlyList<CupDefinition> Cups => cups;
        public TrackCatalog Tracks => tracks;
        public TrackDefinition DefaultSingleTrack => defaultSingleTrack;
        public TrackDefinition EndlessTrack => endlessTrack;
        public EdgePals.Progression.ProgressionConfig Progression => progression;
        public EdgePals.Audio.AudioLibrary Audio => audio;

        public AiProfile ProfileFor(AiSkillTier tier)
        {
            int index = (int)tier;
            return aiProfiles != null && index >= 0 && index < aiProfiles.Length ? aiProfiles[index] : null;
        }

        public CupDefinition FindCup(string cupId)
        {
            for (int i = 0; i < cups.Count; i++)
            {
                if (cups[i] != null && cups[i].CupId == cupId)
                {
                    return cups[i];
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<GameModeDefinition> allModes, List<CupDefinition> allCups, TrackCatalog trackCatalog,
            TrackDefinition single, TrackDefinition endless, AiProfile[] profiles)
        {
            modes = allModes;
            cups = allCups;
            tracks = trackCatalog;
            defaultSingleTrack = single;
            endlessTrack = endless;
            aiProfiles = profiles;
        }

        public void EditorSetProgression(EdgePals.Progression.ProgressionConfig config)
        {
            progression = config;
        }

        public void EditorSetAudio(EdgePals.Audio.AudioLibrary library)
        {
            audio = library;
        }

        public void EditorSetTutorial(TrackDefinition track)
        {
            tutorialTrack = track;
        }
#endif
    }
}
