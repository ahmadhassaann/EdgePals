using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Player
{
    /// <summary>A screen region that owns the touches starting inside it (a HUD button).</summary>
    public interface ITouchBlocker
    {
        bool Blocks(Vector2 screenPosition);
    }

    /// <summary>
    /// Lets UI claim touches without the swipe recogniser knowing anything about UI: a touch
    /// that begins on a registered blocker (or anywhere, while <see cref="BlockAll"/> is set,
    /// e.g. under the pause menu) never turns into a swipe or tap. Player code only asks;
    /// the UI registers. With no blockers registered nothing changes.
    /// </summary>
    public static class TouchBlockers
    {
        private static readonly List<ITouchBlocker> Blockers = new List<ITouchBlocker>(8);

        /// <summary>Claim every touch (a full-screen menu is open).</summary>
        public static bool BlockAll { get; set; }

        public static void Register(ITouchBlocker blocker)
        {
            if (blocker != null && !Blockers.Contains(blocker))
            {
                Blockers.Add(blocker);
            }
        }

        public static void Unregister(ITouchBlocker blocker)
        {
            Blockers.Remove(blocker);
        }

        public static bool IsBlocked(Vector2 screenPosition)
        {
            if (BlockAll)
            {
                return true;
            }

            for (int i = 0; i < Blockers.Count; i++)
            {
                if (Blockers[i].Blocks(screenPosition))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Domain reload off / tests: never carry blockers between play sessions.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Blockers.Clear();
            BlockAll = false;
        }
    }
}
