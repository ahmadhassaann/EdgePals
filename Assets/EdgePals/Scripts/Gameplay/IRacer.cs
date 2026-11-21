using EdgePals.Data;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// The seam between the track system and whatever is running along it.
    ///
    /// Module 3 (track, obstacles, collectibles) only ever talks to a racer through this
    /// interface. Module 2's real swipe-driven pet controller implements it later and drops
    /// straight in - no change to the track, obstacle or collectible code is needed.
    ///
    /// Keep it small. Anything the track does not genuinely need belongs on the controller.
    /// </summary>
    public interface IRacer
    {
        /// <summary>The racer's transform, used for distance and streaming decisions.</summary>
        Transform Transform { get; }

        /// <summary>Name shown in the HUD and the results table.</summary>
        string DisplayName { get; }

        /// <summary>
        /// True for the one racer a person is controlling.
        ///
        /// The track needs this to decide who a pickup belongs to. Three AI pets hoovering up
        /// the coins before the child reaches them would be miserable, and the reward is the
        /// player's progression, so collectibles only ever answer to the player.
        /// </summary>
        bool IsPlayerControlled { get; }

        /// <summary>Lane index the racer currently occupies. 0 is leftmost.</summary>
        int CurrentLane { get; }

        /// <summary>Metres travelled from the start line.</summary>
        float DistanceTravelled { get; }

        /// <summary>True while the racer is airborne and clears jumpable obstacles.</summary>
        bool IsJumping { get; }

        /// <summary>True while the racer is low and clears slideable obstacles.</summary>
        bool IsSliding { get; }

        /// <summary>
        /// Called when the racer fails to avoid an obstacle.
        /// EdgePals never kills or injures the pet: this is a stumble, and the consequence is
        /// lost momentum, handled by the race director.
        /// </summary>
        void OnObstacleHit(ObstacleKind kind);

        /// <summary>Called when the racer picks something up, for squash/sparkle feedback.</summary>
        void OnCollected(CollectibleKind kind);
    }
}
