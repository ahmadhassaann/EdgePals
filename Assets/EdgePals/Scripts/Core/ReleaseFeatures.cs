using UnityEngine;

namespace EdgePals.Core
{
    /// <summary>
    /// P17: features that differ between the Google Play release and development builds.
    ///
    /// Online play (Friends) uses Unity Relay, which sees each player's internet address. The
    /// v1.0 release for children keeps it off, so the release game collects no data at all:
    /// the Friends button and the parent switch are hidden and Unity Gaming Services are never
    /// started. The Editor and development builds keep online play (semester demos, tests).
    /// GameConfig's "Online In Release Builds" can turn it back on for a later release.
    /// </summary>
    public static class ReleaseFeatures
    {
        private static bool? _onlineInRelease;

        /// <summary>True when Friends / online rooms may be shown and Unity services started.</summary>
        public static bool OnlinePlay => Debug.isDebugBuild || _onlineInRelease == true;

        /// <summary>Called by the bootstrap with the GameConfig setting.</summary>
        public static void Configure(bool onlineInReleaseBuilds)
        {
            _onlineInRelease = onlineInReleaseBuilds;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _onlineInRelease = null;
        }
    }
}
