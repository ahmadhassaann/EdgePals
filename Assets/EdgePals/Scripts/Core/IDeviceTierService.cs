using System;

namespace EdgePals.Core
{
    /// <summary>
    /// How much rendering work this device can afford. Maps one-to-one onto the Low, Medium
    /// and High quality levels created by Tools > EdgePals > Setup > Configure Quality Tiers.
    /// </summary>
    public enum DeviceTier
    {
        /// <summary>Vivo Y20 class: about 4 GB RAM, low-end Adreno. No shadows, reduced render scale.</summary>
        Low = 0,

        /// <summary>Mid-range phones. Full render scale, light MSAA, still no real-time shadows.</summary>
        Medium = 1,

        /// <summary>Strong phones and the development PC. One soft shadow cascade, 4x MSAA.</summary>
        High = 2
    }

    /// <summary>
    /// Picks the device tier once on first launch and lets the player override it.
    ///
    /// Later systems (fur shells, particle counts, shadows) read <see cref="CurrentTier"/>
    /// and listen to <see cref="TierChanged"/> rather than querying hardware themselves.
    /// </summary>
    public interface IDeviceTierService : IGameService
    {
        /// <summary>The tier in effect right now: the override if set, otherwise the detected one.</summary>
        DeviceTier CurrentTier { get; }

        /// <summary>What the hardware check chose, regardless of any override.</summary>
        DeviceTier DetectedTier { get; }

        /// <summary>True when the player has not overridden the detected tier.</summary>
        bool IsAutomatic { get; }

        /// <summary>Raised with the new tier whenever <see cref="CurrentTier"/> changes.</summary>
        event Action<DeviceTier> TierChanged;

        /// <summary>Forces a tier, persisted as a setting. Applied immediately.</summary>
        void SetOverride(DeviceTier tier);

        /// <summary>Drops the override and returns to the detected tier.</summary>
        void ClearOverride();

        /// <summary>
        /// P16 adaptive quality: steps the automatic tier down one level (remembered for later
        /// launches). Does nothing with a tier chosen by hand in Settings, or already on Low.
        /// Call between races, never mid-gameplay. Returns true if the tier changed.
        /// </summary>
        bool Demote();
    }
}
