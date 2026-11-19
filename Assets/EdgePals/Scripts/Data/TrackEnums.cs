namespace EdgePals.Data
{
    /// <summary>
    /// The obstacle archetypes available to track designers.
    /// Every one of these is a friendly, non-violent toybox object; nothing here may
    /// read as a weapon or a hazard that hurts the pet.
    /// </summary>
    public enum ObstacleKind
    {
        /// <summary>A low fence or toy block. Cleared by jumping.</summary>
        SmallBarrier = 0,

        /// <summary>A low arch or tunnel. Cleared by sliding.</summary>
        LowTunnel = 1,

        /// <summary>A tall crate. Cannot be passed in-lane; the racer must change lane.</summary>
        Crate = 2,

        /// <summary>A soft bouncing toy that drifts across lanes. Cleared by timing.</summary>
        MovingSoftObstacle = 3
    }

    /// <summary>
    /// What the racer must do to survive an obstacle while staying in its lane.
    ///
    /// This is the heart of track validation: an obstacle row is only solvable if at
    /// least one lane is either empty or clearable by a single in-lane action.
    /// </summary>
    public enum EvasionAction
    {
        /// <summary>Nothing needed; the lane is clear.</summary>
        None = 0,

        Jump = 1,

        Slide = 2,

        /// <summary>Not survivable in-lane. The racer has to be in a different lane.</summary>
        ChangeLane = 3,

        /// <summary>Survivable in-lane by waiting for a gap, because the obstacle moves.</summary>
        Timing = 4
    }

    /// <summary>
    /// Difficulty tier of a track segment, used to build the easy -> moderate -> exciting curve.
    /// </summary>
    public enum SegmentDifficulty
    {
        /// <summary>Opening of the race. Collectibles only, or a single telegraphed obstacle.</summary>
        VeryEasy = 0,

        /// <summary>One obstacle at a time, generous spacing.</summary>
        Easy = 1,

        /// <summary>Two linked actions, or a row that forces a lane choice.</summary>
        Moderate = 2,

        /// <summary>Full-width rows and moving obstacles. Still always fair.</summary>
        Exciting = 3
    }

    /// <summary>The collectible types a player can pick up during a race.</summary>
    public enum CollectibleKind
    {
        /// <summary>Common soft currency, used for customisation unlocks.</summary>
        PawCoin = 0,

        /// <summary>Rare reward, usually placed on a skilful line.</summary>
        Star = 1
    }
}
