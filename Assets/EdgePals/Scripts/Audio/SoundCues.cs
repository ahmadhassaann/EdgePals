using System;

namespace EdgePals.Audio
{
    /// <summary>Menu moments that have a sound (the race's come from <c>RaceEvents</c>).</summary>
    public enum SoundCue
    {
        Buy = 0,
        Equip = 1,
        Error = 2,
        StickerPlace = 3,
        Gift = 4,
        Celebrate = 5
    }

    /// <summary>
    /// The menus' way to ask for a sound without knowing about clips (P13): screens raise a
    /// cue, the <see cref="AudioService"/> decides what it sounds like. Allocation-free.
    /// </summary>
    public static class SoundCues
    {
        public static event Action<SoundCue> Raised;

        /// <summary>A pet says hello (pet chosen, cheering): the pet id.</summary>
        public static event Action<string> PetVoice;

        public static void Raise(SoundCue cue)
        {
            Raised?.Invoke(cue);
        }

        public static void Voice(string petId)
        {
            PetVoice?.Invoke(petId);
        }
    }
}
