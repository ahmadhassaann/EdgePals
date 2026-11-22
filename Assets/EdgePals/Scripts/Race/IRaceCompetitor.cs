using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;

namespace EdgePals.Race
{
    /// <summary>
    /// The seam between the race and whatever is driving a pet that is not the player.
    ///
    /// <see cref="RaceManager"/> talks to its rivals only through this, so it never names the
    /// AI implementation. That keeps race management free of AI code, and it means the same
    /// race can later run a recorded ghost, a tutorial pet or a remote player by adding a
    /// component - without touching the countdown, the ranking or the results.
    ///
    /// A competitor reports how fast it is meant to be and how it recovers; it never sets its
    /// own speed. Speed belongs to <see cref="RaceParticipant"/>, which is the one place a
    /// racer's pace is decided.
    /// </summary>
    public interface IRaceCompetitor
    {
        /// <summary>Pace relative to the track's own speed. Around 1, and bounded by the profile.</summary>
        float SkillMultiplier { get; }

        /// <summary>Speed multiplier the moment this pet stumbles.</summary>
        float StumbleSpeedMultiplier { get; }

        /// <summary>Seconds to recover full speed after a stumble.</summary>
        float StumbleRecoverySeconds { get; }

        /// <summary>
        /// Hands the competitor the track it is about to race on.
        ///
        /// <paramref name="rows"/> are the validated obstacle rows, so a competitor navigates
        /// the same structure the validator proved solvable. <paramref name="seed"/> is fixed
        /// per racer, so a race replays identically - which a child relies on when learning a
        /// track, and the Edge Computing experiments will rely on for a reproducible workload.
        /// </summary>
        void Initialise(TrackConfig config, IReadOnlyList<ObstacleRow> rows, int seed);
    }
}
