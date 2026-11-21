using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EdgePals.Player
{
    /// <summary>
    /// Keyboard controls, so the pet can be played and tested in the Editor without a phone
    /// or a device simulator.
    ///
    ///   A / Left arrow   move one lane left
    ///   D / Right arrow  move one lane right
    ///   Space / W / Up   jump
    ///   S / Down arrow   slide
    ///
    /// It produces exactly the same commands as <see cref="MobileSwipeInput"/> and goes
    /// through the same rules in the controller, so what is tested with a keyboard is what
    /// happens on a phone. It stays in the build rather than being editor-only: a Bluetooth
    /// keyboard, a Chromebook or an Android TV build all get controls for free, and with no
    /// keyboard attached it simply does nothing.
    ///
    /// The project uses the Input System package only, so the legacy Input class would throw
    /// at runtime and is never used here.
    /// </summary>
    /// <remarks>
    /// Runs before the controller (which sits at the default 0), so a command is always
    /// acted on in the same frame the player made it rather than the next one.
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class KeyboardRunnerInput : MonoBehaviour, IRunnerInput
    {
        [Tooltip("Turn off to force swipe-only testing in the Editor.")]
        [SerializeField]
        private bool enableKeyboard = true;

        public event Action<RunnerCommand> CommandIssued;

        /// <summary>Nothing is held between frames, so there is no half-finished input to drop.</summary>
        public void ResetInput()
        {
        }

        private void Update()
        {
            if (!enableKeyboard)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
            {
                CommandIssued?.Invoke(RunnerCommand.MoveLeft);
            }

            if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                CommandIssued?.Invoke(RunnerCommand.MoveRight);
            }

            if (keyboard.spaceKey.wasPressedThisFrame ||
                keyboard.wKey.wasPressedThisFrame ||
                keyboard.upArrowKey.wasPressedThisFrame)
            {
                CommandIssued?.Invoke(RunnerCommand.Jump);
            }

            if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
            {
                CommandIssued?.Invoke(RunnerCommand.Slide);
            }

            if (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)
            {
                CommandIssued?.Invoke(RunnerCommand.UseSignature);
            }
        }
    }
}
