using System.Collections.Generic;
using EdgePals.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The player's place: a big number with its suffix ("1st") on a medal whose shape and
    /// colour change with the place (never colour alone). Bounces when the place changes.
    /// </summary>
    public sealed class PositionWidget : HudWidget
    {
        [Tooltip("The part that bounces.")]
        [SerializeField]
        private RectTransform bounceRoot;

        [Tooltip("Medal art (shape per place).")]
        [SerializeField]
        private Image medal;

        [Tooltip("Place number.")]
        [SerializeField]
        private TMP_Text number;

        [Tooltip("Place suffix: st, nd, rd, th.")]
        [SerializeField]
        private TMP_Text suffix;

        private readonly string[] _suffixes = new string[4];
        private int _shown = -1;
        private UiPulse _bounce;

        public void EditorSetup(RectTransform root, Image medalImage, TMP_Text numberText, TMP_Text suffixText)
        {
            bounceRoot = root;
            medal = medalImage;
            number = numberText;
            suffix = suffixText;
        }

        /// <summary>The place on screen (for tests).</summary>
        public int ShownPlace => _shown;

        protected override void OnBind()
        {
            for (int i = 0; i < _suffixes.Length; i++)
            {
                _suffixes[i] = Ctx.Text(SuffixKeys[i]);
            }

            Ctx.Manager.StandingsChanged += HandleStandings;
            Ctx.Manager.RacerFinished += HandleFinished;
            _shown = -1;
            Show(Ctx.Player.Position, false);
        }

        protected override void OnUnbind()
        {
            Ctx.Manager.StandingsChanged -= HandleStandings;
            Ctx.Manager.RacerFinished -= HandleFinished;
        }

        private static readonly string[] SuffixKeys = { "hud.place.st", "hud.place.nd", "hud.place.rd", "hud.place.th" };

        private void HandleStandings(IReadOnlyList<RaceParticipant> standings)
        {
            Show(Ctx.Player.Position, true);
        }

        private void HandleFinished(RaceParticipant participant, int place)
        {
            if (participant == Ctx.Player)
            {
                Show(place, true);
            }
        }

        private void Show(int place, bool animate)
        {
            place = Mathf.Clamp(place, 1, 99);
            if (place == _shown)
            {
                return;
            }

            _shown = place;
            number.SetText("{0}", place);
            suffix.text = _suffixes[Mathf.Clamp(place - 1, 0, 3)];
            medal.sprite = Ctx.Theme.MedalFor(place);
            medal.color = Ctx.Theme.PlaceColor(place);
            if (animate)
            {
                _bounce.Start(0.45f);
            }
        }

        private void Update()
        {
            if (!Bound || !_bounce.Running)
            {
                return;
            }

            _bounce.Tick(Time.unscaledDeltaTime);
            float s = UiTween.Bounce(_bounce.Progress, 1.3f);
            bounceRoot.localScale = new Vector3(s, s, 1f);
        }
    }
}
