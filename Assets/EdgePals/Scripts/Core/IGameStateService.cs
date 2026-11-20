using System;

namespace EdgePals.Core
{
    /// <summary>
    /// Tracks the current <see cref="GameState"/> and notifies listeners when it changes.
    /// Systems should react to <see cref="StateChanged"/> instead of polling.
    /// </summary>
    public interface IGameStateService : IGameService
    {
        GameState CurrentState { get; }

        GameState PreviousState { get; }

        /// <summary>Raised after the change is applied. Arguments are (previous, current).</summary>
        event Action<GameState, GameState> StateChanged;

        /// <summary>
        /// Moves to <paramref name="newState"/>.
        /// Returns false if the game is already in that state (no event is raised).
        /// </summary>
        bool ChangeState(GameState newState);
    }
}
