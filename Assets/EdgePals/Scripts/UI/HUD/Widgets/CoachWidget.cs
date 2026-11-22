using EdgePals.Core;
using EdgePals.Onboarding;
using TMPro;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// P15: the coach on the race HUD - Puppy School's caption, ghost hand and Skip button, and
    /// the first-time power-up hints in normal races. It only reads the
    /// <see cref="TutorialDirector"/> and <see cref="PowerUpHints"/> (game logic stays out of
    /// the UI). Captions are short, big and paired with the moving hand, so a child who cannot
    /// read yet still sees what to do. Runs on unscaled time: the game itself is slowed.
    /// </summary>
    public sealed class CoachWidget : HudWidget
    {
        [Tooltip("Caption panel (hidden when there is nothing to say).")]
        [SerializeField]
        private GameObject captionRoot;

        [Tooltip("Caption text.")]
        [SerializeField]
        private TMP_Text caption;

        [Tooltip("The ghost hand.")]
        [SerializeField]
        private RectTransform hand;

        [Tooltip("Fades the ghost hand in and out along its swipe.")]
        [SerializeField]
        private CanvasGroup handGroup;

        [Tooltip("Where the hand taps for the signature move (the signature button).")]
        [SerializeField]
        private RectTransform signatureTarget;

        [Tooltip("Puppy School's Skip button (hidden in normal races).")]
        [SerializeField]
        private HudButton skipButton;

        [Tooltip("The Skip button's word (localised at bind time).")]
        [SerializeField]
        private TMP_Text skipLabel;

        [Tooltip("Length of one swipe of the ghost hand, in reference pixels.")]
        [SerializeField]
        private float swipeLength = 260f;

        [Tooltip("Seconds for one demonstration swipe.")]
        [SerializeField]
        [Range(0.4f, 2f)]
        private float swipeSeconds = 1f;

        private TutorialDirector _tutorial;
        private PowerUpHints _hints;
        private string _shownKey;
        private Vector2 _handHome;
        private float _handTime;
        private TutorialGesture _shownGesture;

        public void EditorSetup(GameObject captionPanel, TMP_Text captionText, RectTransform ghostHand, CanvasGroup ghostGroup,
            RectTransform signature, HudButton skip, TMP_Text skipText)
        {
            skipLabel = skipText;
            captionRoot = captionPanel;
            caption = captionText;
            hand = ghostHand;
            handGroup = ghostGroup;
            signatureTarget = signature;
            skipButton = skip;
        }

        /// <summary>The caption key on screen, or null (tests).</summary>
        public string ShownKey => _shownKey;

        /// <summary>True while the ghost hand is on screen.</summary>
        public bool HandShown => hand != null && hand.gameObject.activeSelf;

        protected override void OnBind()
        {
            ServiceLocator.TryGet(out _tutorial);
            ServiceLocator.TryGet(out _hints);
            if (hand != null)
            {
                _handHome = hand.anchoredPosition;
                hand.gameObject.SetActive(false);
            }

            if (captionRoot != null)
            {
                captionRoot.SetActive(false);
            }

            if (skipLabel != null)
            {
                skipLabel.SetText(Ctx.Text("tutorial.skip"));
            }

            if (skipButton != null)
            {
                skipButton.gameObject.SetActive(_tutorial != null);
                skipButton.Clicked += HandleSkip;
            }

            _shownKey = null;
        }

        protected override void OnUnbind()
        {
            if (skipButton != null)
            {
                skipButton.Clicked -= HandleSkip;
            }
        }

        private void HandleSkip()
        {
            if (_tutorial != null)
            {
                _tutorial.Skip();
            }
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            if (_tutorial == null && ServiceLocator.TryGet(out _tutorial) && skipButton != null)
            {
                skipButton.gameObject.SetActive(true);
            }

            if (_hints == null)
            {
                ServiceLocator.TryGet(out _hints);
            }

            string key = _tutorial != null ? _tutorial.CaptionKey : null;
            if (key == null && _hints != null)
            {
                key = _hints.CaptionKey;
            }

            if (!ReferenceEquals(key, _shownKey))
            {
                _shownKey = key;
                if (captionRoot != null)
                {
                    captionRoot.SetActive(key != null);
                }

                if (key != null && caption != null)
                {
                    caption.SetText(Ctx.Text(key));
                }
            }

            TickHand(_tutorial != null ? _tutorial.Gesture : TutorialGesture.None);
        }

        private void TickHand(TutorialGesture gesture)
        {
            if (hand == null)
            {
                return;
            }

            if (gesture != _shownGesture)
            {
                _shownGesture = gesture;
                _handTime = 0f;
                hand.gameObject.SetActive(gesture != TutorialGesture.None);
            }

            if (gesture == TutorialGesture.None)
            {
                return;
            }

            _handTime += Time.unscaledDeltaTime;
            float t = Mathf.Repeat(_handTime / swipeSeconds, 1f);

            if (gesture == TutorialGesture.TapSignature)
            {
                Vector2 at = signatureTarget != null
                    ? (Vector2)hand.parent.InverseTransformPoint(signatureTarget.position) + new Vector2(40f, -70f)
                    : _handHome;
                float press = Mathf.Sin(t * Mathf.PI * 2f) * 0.5f + 0.5f;
                hand.anchoredPosition = at + new Vector2(0f, 30f * press);
                float s = Mathf.Lerp(0.9f, 1.05f, press);
                hand.localScale = new Vector3(s, s, 1f);
                if (handGroup != null)
                {
                    handGroup.alpha = 1f;
                }

                return;
            }

            Vector2 direction = Direction(gesture, t);
            float eased = UiTween.EaseInOutSine(Mathf.Clamp01(t * 1.25f));
            hand.anchoredPosition = _handHome + direction * (swipeLength * (eased - 0.5f));
            hand.localScale = Vector3.one;
            if (handGroup != null)
            {
                // Fades in, swipes, fades out, repeats.
                handGroup.alpha = t < 0.15f ? t / 0.15f : t > 0.8f ? Mathf.Clamp01((1f - t) / 0.2f) : 1f;
            }
        }

        private float _sidewaysSign = 1f;

        private Vector2 Direction(TutorialGesture gesture, float t)
        {
            switch (gesture)
            {
                case TutorialGesture.SwipeLeft: return Vector2.left;
                case TutorialGesture.SwipeRight: return Vector2.right;
                case TutorialGesture.SwipeUp: return Vector2.up;
                case TutorialGesture.SwipeDown: return Vector2.down;
                default:
                    // Either way works: the hand alternates left and right each swipe.
                    int swipe = (int)(_handTime / swipeSeconds);
                    _sidewaysSign = (swipe & 1) == 0 ? 1f : -1f;
                    return new Vector2(_sidewaysSign, 0f);
            }
        }
    }
}
