using System;

namespace EdgePals.Player
{
    /// <summary>
    /// The four things a player can ask the pet to do. Nothing device-specific: a swipe, a
    /// key and (later) a tutorial script all produce the same four commands.
    /// </summary>
    public enum RunnerCommand
    {
        MoveLeft = 0,
        MoveRight = 1,
        Jump = 2,
        Slide = 3,

        /// <summary>The pet's signature move (P05). Ignored until it is charged.</summary>
        UseSignature = 4
    }

    /// <summary>
    /// The seam between input devices and the controller.
    ///
    /// <see cref="RunnerController"/> collects every component on its GameObject that
    /// implements this and listens to all of them, so touch and keyboard are simply two
    /// independent sources rather than two branches inside one script. Adding gamepad
    /// support, or a scripted replay for the Edge Computing experiments, means adding a
    /// component - no change to the controller.
    ///
    /// Implementations must only raise commands, never act on the pet: what a command is
    /// allowed to do right now is the controller's decision.
    /// </summary>
    public interface IRunnerInput
    {
        /// <summary>Raised the instant a command is recognised.</summary>
        event Action<RunnerCommand> CommandIssued;

        /// <summary>
        /// Drops any half-recognised input. Called when the pet is reset or the race is
        /// interrupted, so a finger held across a pause cannot fire a command afterwards.
        /// </summary>
        void ResetInput();
    }
}
