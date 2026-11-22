using System.Collections.Generic;
using EdgePals.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Small friendly toasts when places change: "Luna passed you!" / "You passed Pepper!",
    /// with that pet's head. At most one every few seconds, so a close pack does not spam the
    /// screen. Names are cached at bind and the text is built in a reusable char buffer.
    /// </summary>
    public sealed class CalloutWidget : HudWidget
    {
        [Tooltip("The toast, hidden between callouts.")]
        [SerializeField]
        private CanvasGroup toast;

        [Tooltip("The part that slides in.")]
        [SerializeField]
        private RectTransform slideRoot;

        [Tooltip("Callout text.")]
        [SerializeField]
        private TMP_Text label;

        [Tooltip("The other pet's head.")]
        [SerializeField]
        private Image head;

        [Tooltip("Least time between two callouts, in seconds.")]
        [SerializeField]
        [Range(1f, 10f)]
        private float minInterval = 3f;

        [Tooltip("Seconds a callout stays up.")]
        [SerializeField]
        [Range(1f, 4f)]
        private float showSeconds = 2f;

        [Tooltip("No callouts in the first seconds after GO, while the pack sorts itself out.")]
        [SerializeField]
        [Range(0f, 6f)]
        private float quietAfterGo = 2.5f;

        private readonly CharBuffer _buffer = new CharBuffer(96);
        private string[] _names = new string[0];
        private string _passedYou;
        private string _youPassed;
        private int _lastPosition;
        private float _nextAllowed;
        private UiPulse _life;
        private Vector2 _home;

        public void EditorSetup(CanvasGroup group, RectTransform slide, TMP_Text text, Image headImage)
        {
            toast = group;
            slideRoot = slide;
            label = text;
            head = headImage;
        }

        protected override void OnBind()
        {
            _passedYou = Ctx.Text("hud.callout.passedyou");
            _youPassed = Ctx.Text("hud.callout.youpassed");
            _home = slideRoot.anchoredPosition;

            IReadOnlyList<RaceParticipant> field = Ctx.Manager.Participants;
            _names = new string[field.Count];
            for (int i = 0; i < field.Count; i++)
            {
                _names[i] = field[i].DisplayName;
            }

            Ctx.Manager.StandingsChanged += HandleStandings;
            OnRaceReset();
        }

        protected override void OnUnbind()
        {
            Ctx.Manager.StandingsChanged -= HandleStandings;
        }

        public override void OnRaceReset()
        {
            _life.Stop();
            toast.alpha = 0f;
            _lastPosition = Ctx.Player.Position;
            _nextAllowed = 0f;
        }

        private void HandleStandings(IReadOnlyList<RaceParticipant> standings)
        {
            int position = Ctx.Player.Position;
            int previous = _lastPosition;
            _lastPosition = position;

            if (position == previous || Ctx.Manager.State != RaceState.Racing ||
                Ctx.Manager.ElapsedSeconds < quietAfterGo || Time.time < _nextAllowed || Ctx.Player.HasFinished)
            {
                return;
            }

            // Dropped back: the pet now just ahead passed us. Moved up: we passed the one now just behind.
            bool passedByRival = position > previous;
            int otherIndex = passedByRival ? position - 2 : position;
            if (otherIndex < 0 || otherIndex >= standings.Count)
            {
                return;
            }

            RaceParticipant other = standings[otherIndex];
            string name = other.RacerId >= 0 && other.RacerId < _names.Length ? _names[other.RacerId] : string.Empty;
            _buffer.Clear().AppendTemplate(passedByRival ? _passedYou : _youPassed, name).ApplyTo(label);
            head.sprite = Ctx.HeadFor(other);
            _nextAllowed = Time.time + minInterval;
            _life.Start(showSeconds);
        }

        private void Update()
        {
            if (!Bound || !_life.Running)
            {
                return;
            }

            _life.Tick(Time.deltaTime);
            float t = _life.Progress;
            float slideIn = UiTween.EaseOutBack(Mathf.Clamp01(t * 5f));
            slideRoot.anchoredPosition = _home + new Vector2(0f, (1f - slideIn) * 120f);
            toast.alpha = t < 0.8f ? 1f : 1f - (t - 0.8f) / 0.2f;
            if (!_life.Running)
            {
                toast.alpha = 0f;
            }
        }
    }
}
