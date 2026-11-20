using System;
using EdgePals.Utilities;

namespace EdgePals.Core
{
    /// <summary>
    /// Plain C# implementation of <see cref="IGameStateService"/>.
    ///
    /// Deliberately has no transition rule table: at this stage the extra
    /// validation would cost more than it prevents. Add rules only if a real
    /// bug shows they are needed.
    /// </summary>
    public sealed class GameStateService : IGameStateService
    {
        public GameState CurrentState { get; private set; } = GameState.Booting;

        public GameState PreviousState { get; private set; } = GameState.Booting;

        public event Action<GameState, GameState> StateChanged;

        public void Initialize()
        {
            CurrentState = GameState.Booting;
            PreviousState = GameState.Booting;
        }

        public void Shutdown()
        {
            // Drop subscribers so destroyed objects are not kept alive by this event.
            StateChanged = null;
        }

        public bool ChangeState(GameState newState)
        {
            if (newState == CurrentState)
            {
                return false;
            }

            PreviousState = CurrentState;
            CurrentState = newState;

            GameLog.Info($"Game state: {PreviousState} -> {CurrentState}");
            StateChanged?.Invoke(PreviousState, CurrentState);
            return true;
        }
    }
}
