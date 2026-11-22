using System;
using EdgePals.Player;
using UnityEngine;

namespace EdgePals.Race
{
    /// <summary>
    /// Pauses a race: time scale 0 (so the race clock, every power-up timer and every pet stop
    /// together), audio paused, and swipes ignored so nothing queues up behind the menu.
    ///
    /// Game flow, not UI: the pause button is just one caller. Static because there is only
    /// ever one game clock; <see cref="ResetStatics"/> makes sure a pause never survives a
    /// scene change or an editor play session.
    /// </summary>
    public static class RacePause
    {
        public static bool IsPaused { get; private set; }

        /// <summary>Raised with the new paused state.</summary>
        public static event Action<bool> Changed;

        public static void Pause()
        {
            if (IsPaused)
            {
                return;
            }

            IsPaused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            TouchBlockers.BlockAll = true;
            Changed?.Invoke(true);
        }

        public static void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            TouchBlockers.BlockAll = false;
            Changed?.Invoke(false);
        }

        /// <summary>Leaving the race scene (restart, quit): always back to normal time.</summary>
        public static void Clear()
        {
            Resume();
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
            Changed = null;
        }
    }
}
