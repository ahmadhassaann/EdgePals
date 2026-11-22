namespace EdgePals.Race
{
    /// <summary>
    /// Where a race is in its lifecycle.
    ///
    /// One enum, owned by <see cref="RaceManager"/>, is what lets the HUD, the audio and
    /// later the results screen all react to the same thing without knowing about each
    /// other. It is deliberately separate from <see cref="EdgePals.Core.GameState"/>: that
    /// says what the player is doing across the whole game, this says what is happening
    /// inside one race.
    /// </summary>
    public enum RaceState
    {
        /// <summary>Track built, pets on the start line, nothing moving yet.</summary>
        Waiting = 0,

        /// <summary>3, 2, 1 - the pets are still frozen.</summary>
        Countdown = 1,

        /// <summary>GO has been called and the field is running.</summary>
        Racing = 2,

        /// <summary>Every racer is home, or the grace period has run out. The clock is stopped.</summary>
        RaceComplete = 3,

        /// <summary>Results have been generated and handed to whoever is listening.</summary>
        Results = 4
    }
}
