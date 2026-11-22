using EdgePals.PowerUps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The active power-up: its icon in a circle with a radial ring that empties as it runs
    /// out, plus the whole seconds left. The bubble shield has its own slot beside it.
    ///
    /// Reads the pet's <see cref="PowerUpState"/> directly rather than keeping its own timer,
    /// so the ring is always exactly the gameplay value - and stops when the game is paused,
    /// because the state does.
    /// </summary>
    public sealed class PowerUpWidget : HudWidget
    {
        [Header("Timed power-up")]
        [Tooltip("Whole slot, hidden when no timed power-up is running.")]
        [SerializeField]
        private GameObject timedRoot;

        [SerializeField]
        private Image timedIcon;

        [Tooltip("Radial ring (Image Filled, Radial 360).")]
        [SerializeField]
        private Image timedRing;

        [Tooltip("Seconds left.")]
        [SerializeField]
        private TMP_Text timedSeconds;

        [Header("Shield")]
        [Tooltip("Shield slot, hidden when the pet has no shield.")]
        [SerializeField]
        private GameObject shieldRoot;

        [Tooltip("Radial ring for the shield's remaining time.")]
        [SerializeField]
        private Image shieldRing;

        private PowerUpDefinition _shownTimed;
        private float _timedDuration;
        private float _shownTimedFill = -1f;
        private int _shownTimedSeconds = -1;
        private bool _shieldShown;
        private float _shieldDuration;
        private float _shownShieldFill = -1f;
        private UiPulse _pop;

        public void EditorSetup(GameObject timed, Image icon, Image ring, TMP_Text seconds, GameObject shield, Image shieldTimer)
        {
            timedRoot = timed;
            timedIcon = icon;
            timedRing = ring;
            timedSeconds = seconds;
            shieldRoot = shield;
            shieldRing = shieldTimer;
        }

        protected override void OnBind()
        {
            OnRaceReset();
        }

        public override void OnRaceReset()
        {
            _shownTimed = null;
            _shieldShown = false;
            timedRoot.SetActive(false);
            shieldRoot.SetActive(false);
        }

        /// <summary>The fraction the ring currently shows (for tests).</summary>
        public float TimedFill => timedRing != null ? timedRing.fillAmount : 0f;

        private void Update()
        {
            if (!Bound || Ctx.Powers == null)
            {
                return;
            }

            PowerUpState state = Ctx.Powers.State;
            UpdateTimed(state);
            UpdateShield(state);

            if (_pop.Running)
            {
                _pop.Tick(Time.deltaTime);
                float s = UiTween.Bounce(_pop.Progress, 1.3f);
                timedRoot.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private void UpdateTimed(PowerUpState state)
        {
            PowerUpDefinition timed = state.TimedRemaining > 0f ? state.Timed : null;
            if (timed != _shownTimed)
            {
                _shownTimed = timed;
                timedRoot.SetActive(timed != null);
                if (timed == null)
                {
                    return;
                }

                timedIcon.sprite = timed.Icon;
                timedRing.color = timed.Color;
                _timedDuration = Mathf.Max(0.01f, state.TimedRemaining);
                _shownTimedFill = -1f;
                _shownTimedSeconds = -1;
                _pop.Start(0.4f);
            }

            if (timed == null)
            {
                return;
            }

            // A second pickup of the same power-up refreshes it: the ring starts full again.
            if (state.TimedRemaining > _timedDuration)
            {
                _timedDuration = state.TimedRemaining;
            }

            float fill = state.TimedRemaining / _timedDuration;
            if (Mathf.Abs(fill - _shownTimedFill) >= 0.002f)
            {
                _shownTimedFill = fill;
                timedRing.fillAmount = fill;
            }

            int seconds = Mathf.CeilToInt(state.TimedRemaining);
            if (seconds != _shownTimedSeconds)
            {
                _shownTimedSeconds = seconds;
                timedSeconds.SetText("{0}", seconds);
            }
        }

        private void UpdateShield(PowerUpState state)
        {
            bool shield = state.HasShield;
            if (shield != _shieldShown)
            {
                _shieldShown = shield;
                shieldRoot.SetActive(shield);
                _shieldDuration = Mathf.Max(0.01f, state.ShieldRemaining);
                _shownShieldFill = -1f;
            }

            if (!shield)
            {
                return;
            }

            if (state.ShieldRemaining > _shieldDuration)
            {
                _shieldDuration = state.ShieldRemaining;
            }

            float fill = state.ShieldRemaining / _shieldDuration;
            if (Mathf.Abs(fill - _shownShieldFill) >= 0.002f)
            {
                _shownShieldFill = fill;
                shieldRing.fillAmount = fill;
            }
        }
    }
}
