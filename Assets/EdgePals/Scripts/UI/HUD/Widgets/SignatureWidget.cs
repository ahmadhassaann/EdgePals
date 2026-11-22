using EdgePals.Player;
using EdgePals.PowerUps;
using EdgePals.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The big round signature-move button: the pet's move icon, a ring that fills with Paw
    /// Coins, and - when charged - a glow, a gentle pulse and the word "Ready!". Pressing it
    /// sends the same UseSignature command a double tap does, through the runner's normal
    /// input gate, so the HUD never fires the move itself.
    /// </summary>
    public sealed class SignatureWidget : HudWidget
    {
        [Tooltip("The button.")]
        [SerializeField]
        private HudButton button;

        [Tooltip("Pulses when ready.")]
        [SerializeField]
        private RectTransform pulseRoot;

        [Tooltip("The pet's move icon.")]
        [SerializeField]
        private Image icon;

        [Tooltip("Charge ring (Image Filled, Radial 360).")]
        [SerializeField]
        private Image chargeRing;

        [Tooltip("Glow shown when ready.")]
        [SerializeField]
        private Image glow;

        [Tooltip("'Ready!' word shown when charged.")]
        [SerializeField]
        private TMP_Text readyLabel;

        private float _shownCharge = -1f;
        private bool _shownReady;
        private bool _hasSignature;
        private UiPulse _burst;

        public void EditorSetup(HudButton signatureButton, RectTransform pulse, Image moveIcon, Image ring, Image glowImage,
            TMP_Text ready)
        {
            button = signatureButton;
            pulseRoot = pulse;
            icon = moveIcon;
            chargeRing = ring;
            glow = glowImage;
            readyLabel = ready;
        }

        /// <summary>What the charge ring shows (for tests).</summary>
        public float ChargeShown => chargeRing.fillAmount;

        /// <summary>Whether "Ready!" is showing (for tests).</summary>
        public bool ReadyShown => readyLabel.enabled;

        public HudButton Button => button;

        protected override void OnBind()
        {
            readyLabel.text = Ctx.Text("hud.ready");
            button.Clicked += HandleClicked;
            _hasSignature = false;
            _shownCharge = -1f;
            SetReady(false);
            RefreshSignature();
        }

        protected override void OnUnbind()
        {
            button.Clicked -= HandleClicked;
        }

        public override void OnRaceEvent(in RaceEventData e)
        {
            if (e.Type == RaceEventType.SignatureUsed && e.RacerId == Ctx.PlayerId)
            {
                _burst.Start(0.5f);
            }
        }

        private void HandleClicked()
        {
            if (Ctx != null && Ctx.Runner != null)
            {
                Ctx.Runner.IssueCommand(RunnerCommand.UseSignature);
            }
        }

        /// <summary>The pet's signature is resolved during the race setup, so it is picked up whenever it appears.</summary>
        private void RefreshSignature()
        {
            SignatureMoveDefinition move = Ctx.Powers != null ? Ctx.Powers.Signature : null;
            _hasSignature = move != null;
            button.gameObject.SetActive(_hasSignature);
            if (_hasSignature)
            {
                icon.sprite = move.Icon != null ? move.Icon : Ctx.Theme.star;
            }
        }

        private void SetReady(bool ready)
        {
            _shownReady = ready;
            glow.enabled = ready;
            readyLabel.enabled = ready;
            button.Interactable = ready;
            if (!ready)
            {
                pulseRoot.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            if (!_hasSignature)
            {
                RefreshSignature();
                return;
            }

            PowerUpState state = Ctx.Powers.State;
            float charge = state.SignatureCharge01;
            if (Mathf.Abs(charge - _shownCharge) >= 0.005f || (charge >= 1f && _shownCharge < 1f))
            {
                _shownCharge = charge;
                chargeRing.fillAmount = charge;
            }

            bool ready = state.SignatureReady;
            if (ready != _shownReady)
            {
                SetReady(ready);
            }

            if (_burst.Running)
            {
                _burst.Tick(Time.deltaTime);
                float s = UiTween.Bounce(_burst.Progress, 1.35f);
                pulseRoot.localScale = new Vector3(s, s, 1f);
            }
            else if (ready)
            {
                // A calm "press me" breathing, not a frantic flash.
                float s = 1f + 0.06f * Mathf.Sin(Time.time * 5f);
                pulseRoot.localScale = new Vector3(s, s, 1f);
                glow.canvasRenderer.SetAlpha(0.7f + 0.3f * Mathf.Sin(Time.time * 5f));
            }
        }
    }
}
