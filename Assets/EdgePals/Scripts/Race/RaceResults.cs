using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Race
{
    /// <summary>How well one racer played (P08 scoring). Never affects placing.</summary>
    public struct RacerStats
    {
        public int Score;
        public int Coins;
        public int Stars;
        public int CleanPasses;
        public int PerfectActions;
        public int NearMisses;

        /// <summary>Highest combo multiplier reached (1-5).</summary>
        public int BestCombo;

        /// <summary>Power-up bubbles collected plus signature moves used.</summary>
        public int PowerUpsUsed;
    }

    /// <summary>Supplies per-racer stats when results are generated (the race scene's ScoreSystem).</summary>
    public interface IRacerStatsProvider
    {
        bool TryGetStats(int racerId, out RacerStats stats);
    }

    /// <summary>How one racer's race ended.</summary>
    public readonly struct RacerResult
    {
        public readonly string DisplayName;
        public readonly bool IsPlayer;

        /// <summary>Final place, 1 is the winner.</summary>
        public readonly int Position;

        /// <summary>True if this racer actually crossed the line.</summary>
        public readonly bool Finished;

        /// <summary>Seconds from GO to the line. Only meaningful when <see cref="Finished"/>.</summary>
        public readonly float FinishTime;

        /// <summary>Metres covered. This is what a racer that did not finish is ranked on.</summary>
        public readonly float DistanceTravelled;

        public readonly int ObstacleHits;

        /// <summary>Race slot (stable across a cup's rounds). -1 when unknown.</summary>
        public readonly int RacerId;

        /// <summary>Score, coins, stars, style counts, best combo, power-ups used.</summary>
        public readonly RacerStats Stats;

        /// <summary>Grand Prix points earned in this race (filled in by the session).</summary>
        public readonly int RoundPoints;

        /// <summary>Which pet this racer was (P10: the podium shows the right pets). Empty when unknown.</summary>
        public readonly string PetId;

        public RacerResult(
            string displayName, bool isPlayer, int position, bool finished,
            float finishTime, float distanceTravelled, int obstacleHits)
            : this(displayName, isPlayer, position, finished, finishTime, distanceTravelled, obstacleHits, -1, default, 0)
        {
        }

        public RacerResult(
            string displayName, bool isPlayer, int position, bool finished,
            float finishTime, float distanceTravelled, int obstacleHits, int racerId, RacerStats stats, int roundPoints,
            string petId = null)
        {
            PetId = petId ?? string.Empty;
            DisplayName = displayName;
            IsPlayer = isPlayer;
            Position = position;
            Finished = finished;
            FinishTime = finishTime;
            DistanceTravelled = distanceTravelled;
            ObstacleHits = obstacleHits;
            RacerId = racerId;
            Stats = stats;
            RoundPoints = roundPoints;
        }

        public RacerResult WithRoundPoints(int points)
        {
            return new RacerResult(DisplayName, IsPlayer, Position, Finished, FinishTime, DistanceTravelled, ObstacleHits,
                RacerId, Stats, points, PetId);
        }

        /// <summary>Gap behind the winner, in seconds. Zero for the winner and for a non-finisher.</summary>
        public float GapToWinner(float winnerTime)
        {
            return Finished ? FinishTime - winnerTime : 0f;
        }
    }

    /// <summary>
    /// Everything that happened in one race, generated once when the race completes.
    ///
    /// This is the handover point to the results screen and to save progression. It is a
    /// plain object with no references back into the scene, so it stays valid after the race
    /// scene is unloaded - which is exactly when the results screen needs to read it.
    /// </summary>
    public sealed class RaceResults
    {
        /// <summary>Stable track id, for best-time records in the save file.</summary>
        public string TrackId { get; }

        public string TrackName { get; }

        /// <summary>Seconds from GO until the race was declared complete.</summary>
        public float RaceDurationSeconds { get; }

        /// <summary>Paw coins the player picked up. Rivals never collect.</summary>
        public int PawCoins { get; }

        /// <summary>Stars the player picked up.</summary>
        public int Stars { get; }

        /// <summary>The player's final place, 1 to the number of racers.</summary>
        public int PlayerPosition { get; }

        public bool PlayerFinished { get; }

        /// <summary>The player's time, or 0 if they did not finish.</summary>
        public float PlayerTime { get; }

        /// <summary>Every racer, in finishing order.</summary>
        public IReadOnlyList<RacerResult> Placings => _placings;

        /// <summary>Stars on the whole track (for the all-stars bonus). 0 when unknown.</summary>
        public int TotalStars { get; }

        /// <summary>True for an Endless run: one racer, ranked by distance, no finish line.</summary>
        public bool IsEndless { get; }

        private readonly List<RacerResult> _placings;

        public RaceResults(
            string trackId, string trackName, float raceDurationSeconds,
            int pawCoins, int stars, IReadOnlyList<RacerResult> placings)
            : this(trackId, trackName, raceDurationSeconds, pawCoins, stars, placings, 0, false)
        {
        }

        public RaceResults(
            string trackId, string trackName, float raceDurationSeconds,
            int pawCoins, int stars, IReadOnlyList<RacerResult> placings, int totalStars, bool isEndless)
        {
            TrackId = trackId;
            TrackName = trackName;
            RaceDurationSeconds = raceDurationSeconds;
            PawCoins = pawCoins;
            Stars = stars;
            TotalStars = totalStars;
            IsEndless = isEndless;
            _placings = placings != null ? new List<RacerResult>(placings) : new List<RacerResult>();
            IReadOnlyList<RacerResult> placingsView = _placings;
            placings = placingsView;

            PlayerPosition = placings != null ? placings.Count : 0;

            for (int i = 0; placings != null && i < placings.Count; i++)
            {
                if (!placings[i].IsPlayer)
                {
                    continue;
                }

                PlayerPosition = placings[i].Position;
                PlayerFinished = placings[i].Finished;
                PlayerTime = placings[i].FinishTime;
                break;
            }
        }

        /// <summary>Records each racer's Grand Prix points for this race (called by the session).</summary>
        public void SetRoundPoints(int racerId, int points)
        {
            for (int i = 0; i < _placings.Count; i++)
            {
                if (_placings[i].RacerId == racerId)
                {
                    _placings[i] = _placings[i].WithRoundPoints(points);
                    return;
                }
            }
        }

        /// <summary>The player's line, or default when there is no player.</summary>
        public RacerResult PlayerResult
        {
            get
            {
                for (int i = 0; i < _placings.Count; i++)
                {
                    if (_placings[i].IsPlayer)
                    {
                        return _placings[i];
                    }
                }

                return default;
            }
        }

        /// <summary>The winner's time, used to work out everyone else's gap.</summary>
        public float WinnerTime =>
            Placings != null && Placings.Count > 0 && Placings[0].Finished ? Placings[0].FinishTime : 0f;

        /// <summary>One-line summary for the console and, later, the results banner.</summary>
        public string Describe()
        {
            var builder = new System.Text.StringBuilder();
            builder.Append(TrackName).Append(" - player finished ").Append(PlayerPosition)
                   .Append(" of ").Append(Placings != null ? Placings.Count : 0);

            if (PlayerFinished)
            {
                builder.Append(" in ").Append(PlayerTime.ToString("0.00")).Append('s');
            }

            builder.Append(", ").Append(PawCoins).Append(" paw coins, ").Append(Stars).Append(" stars.");

            for (int i = 0; Placings != null && i < Placings.Count; i++)
            {
                RacerResult result = Placings[i];
                builder.Append("\n  ").Append(result.Position).Append(". ").Append(result.DisplayName);

                if (result.Finished)
                {
                    builder.Append("  ").Append(result.FinishTime.ToString("0.00")).Append('s');

                    if (result.Position > 1)
                    {
                        builder.Append("  (+").Append(result.GapToWinner(WinnerTime).ToString("0.00"))
                               .Append("s)");
                    }
                }
                else
                {
                    builder.Append("  did not finish (").Append(result.DistanceTravelled.ToString("0"))
                           .Append("m)");
                }

                builder.Append("   score ").Append(result.Stats.Score).Append(", best combo x").Append(Mathf.Max(1, result.Stats.BestCombo));
                if (result.RoundPoints > 0)
                {
                    builder.Append(", +").Append(result.RoundPoints).Append(" pts");
                }

                if (result.IsPlayer)
                {
                    builder.Append("   <- you");
                }
            }

            return builder.ToString();
        }
    }
}
