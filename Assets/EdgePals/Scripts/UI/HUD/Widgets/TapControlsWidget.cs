using EdgePals.Core;
using EdgePals.Onboarding;
using EdgePals.Player;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// P15 accessibility: big on-screen buttons for left, right, jump and slide, for children
    /// who find swiping hard. Shown only when Tap Controls is on in Settings; swipes keep working
    /// alongside them (the buttons are touch blockers, so pressing one is never read as a swipe).
    /// The buttons act the moment a finger goes down and go through the same command gate as a
    /// swipe. Left-handed mirroring is done by the HUD controller (both groups are in its list).
    /// In Puppy School the button for the move being taught pulses.
    /// </summary>
    public sealed class TapControlsWidget : HudWidget
    {
        [Tooltip("Parent of all the tap buttons; hidden when Tap Controls is off.")]
        [SerializeField]
        private GameObject root;

        [Tooltip("Move one lane left.")]
        [SerializeField]
        private HudButton left;

        [Tooltip("Move one lane right.")]
        [SerializeField]
        private HudButton right;

        [Tooltip("Jump.")]
        [SerializeField]
        private HudButton jump;

        [Tooltip("Slide.")]
        [SerializeField]
        private HudButton slide;

        private TutorialDirector _tutorial;
        private RectTransform _pulsing;
        private float _pulseTime;

        public void EditorSetup(GameObject group, HudButton leftButton, HudButton rightButton, HudButton jumpButton, HudButton slideButton)
        {
            root = group;
            left = leftButton;
            right = rightButton;
            jump = jumpButton;
            slide = slideButton;
        }

        /// <summary>True when the buttons are on screen.</summary>
        public bool IsShown => root != null && root.activeSelf;

        public HudButton Left => left;
        public HudButton Right => right;
        public HudButton Jump => jump;
        public HudButton Slide => slide;

        protected override void OnBind()
        {
            bool on = ServiceLocator.TryGet(out ISettingsService settings) && settings.TapControls;
            if (root != null)
            {
                root.SetActive(on);
            }

            ServiceLocator.TryGet(out _tutorial);
            Hook(left, OnLeft, true);
            Hook(right, OnRight, true);
            Hook(jump, OnJump, true);
            Hook(slide, OnSlide, true);
        }

        protected override void OnUnbind()
        {
            Hook(left, OnLeft, false);
            Hook(right, OnRight, false);
            Hook(jump, OnJump, false);
            Hook(slide, OnSlide, false);
        }

        private static void Hook(HudButton button, System.Action handler, bool on)
        {
            if (button == null)
            {
                return;
            }

            if (on)
            {
                button.Pressed += handler;
            }
            else
            {
                button.Pressed -= handler;
            }
        }

        private void OnLeft() => Issue(RunnerCommand.MoveLeft);
        private void OnRight() => Issue(RunnerCommand.MoveRight);
        private void OnJump() => Issue(RunnerCommand.Jump);
        private void OnSlide() => Issue(RunnerCommand.Slide);

        private void Issue(RunnerCommand command)
        {
            if (Bound && Ctx.Runner != null)
            {
                Ctx.Runner.IssueCommand(command);
            }
        }

        private void Update()
        {
            if (!Bound || root == null || !root.activeSelf)
            {
                return;
            }

            RectTransform wanted = null;
            if (_tutorial != null && _tutorial.Gesture != TutorialGesture.None)
            {
                wanted = ButtonFor(_tutorial.ExpectedCommand);
            }

            if (wanted != _pulsing)
            {
                if (_pulsing != null)
                {
                    _pulsing.localScale = Vector3.one;
                }

                _pulsing = wanted;
                _pulseTime = 0f;
            }

            if (_pulsing != null)
            {
                _pulseTime += Time.unscaledDeltaTime;
                float s = 1f + 0.12f * Mathf.Abs(Mathf.Sin(_pulseTime * 5f));
                _pulsing.localScale = new Vector3(s, s, 1f);
            }
        }

        private RectTransform ButtonFor(RunnerCommand command)
        {
            HudButton button = command == RunnerCommand.MoveLeft ? left
                : command == RunnerCommand.MoveRight ? right
                : command == RunnerCommand.Jump ? jump
                : command == RunnerCommand.Slide ? slide
                : null;
            return button != null ? (RectTransform)button.transform : null;
        }
    }
}
