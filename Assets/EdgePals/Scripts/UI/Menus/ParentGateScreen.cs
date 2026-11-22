using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The adult gate in front of the parent area: hold the button for three seconds (a ring
    /// fills), then answer "7 x 8 = ?" on a number pad. Passing replaces this screen with the
    /// parent area; Back leaves. See <see cref="ParentGate"/> for the rules.
    /// </summary>
    public sealed class ParentGateScreen : MenuScreen
    {
        private GameObject _holdStep;
        private GameObject _questionStep;
        private Image _holdRing;
        private HoldButton _holdButton;
        private TMP_Text _question;
        private TMP_Text _answer;
        private ParentGate _gate;
        private UiPulse _shake;
        private RectTransform _answerRect;

        public ParentGate Gate => _gate;

        protected override void OnAttach()
        {
            _holdStep = Part<RectTransform>("Hold").gameObject;
            _questionStep = Part<RectTransform>("Question").gameObject;
            _holdRing = Part<Image>("Hold/Button/Ring");
            _holdButton = Part<HoldButton>("Hold/Button");
            _question = Part<TMP_Text>("Question/Text");
            _answer = Part<TMP_Text>("Question/Answer/Text");
            _answerRect = (RectTransform)_answer.transform.parent;
            for (int digit = 0; digit <= 9; digit++)
            {
                int d = digit;
                Button("Question/Pad/D" + digit, () => Type(d));
            }

            Button("Question/Pad/Delete", Delete);
            Button("Question/Pad/Ok", Submit);
            Button("Back", () => Router.Back());
        }

        protected override void OnShow(object argument)
        {
            _gate = new ParentGate(System.Environment.TickCount);
            ShowStep();
        }

        private void ShowStep()
        {
            bool asking = _gate.HoldComplete;
            _holdStep.SetActive(!asking);
            _questionStep.SetActive(asking);
            _holdRing.fillAmount = _gate.HoldProgress;
            _question.SetText("{0} x {1} = ?", _gate.A, _gate.B);
            _answer.text = _gate.Typed;
        }

        public void Type(int digit)
        {
            _gate.TypeDigit(digit);
            _answer.text = _gate.Typed;
        }

        public void Delete()
        {
            _gate.Delete();
            _answer.text = _gate.Typed;
        }

        public void Submit()
        {
            if (_gate.Submit())
            {
                Router.Replace("parents");
                return;
            }

            _shake.Start(0.4f);
            ShowStep();
        }

        /// <summary>For tests: completes the hold step as if the button was held for three seconds.</summary>
        public void CompleteHold()
        {
            _gate.Hold(ParentGate.HoldSeconds, true);
            ShowStep();
        }

        protected override void Update()
        {
            base.Update();
            if (_gate == null)
            {
                return;
            }

            if (!_gate.HoldComplete)
            {
                _gate.Hold(Time.unscaledDeltaTime, _holdButton != null && _holdButton.IsHeld);
                _holdRing.fillAmount = _gate.HoldProgress;
                if (_gate.HoldComplete)
                {
                    ShowStep();
                }
            }

            if (_shake.Running)
            {
                _shake.Tick(Time.unscaledDeltaTime);
                _answerRect.anchoredPosition = new Vector2(UiTween.Shake(_shake.Progress, 16f), _answerRect.anchoredPosition.y);
            }
        }
    }
}
