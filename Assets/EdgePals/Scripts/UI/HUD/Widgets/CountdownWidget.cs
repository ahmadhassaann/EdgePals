using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Huge "3", "2", "1", "GO!" in the middle of the screen. Each number pops in with a
    /// bounce; on GO the player's pet head cheers (a happy wiggle) and everything fades away.
    /// Each count has its own colour, but the number itself is what carries the meaning.
    /// </summary>
    public sealed class CountdownWidget : HudWidget
    {
        [Tooltip("Shown/hidden as a whole.")]
        [SerializeField]
        private CanvasGroup group;

        [Tooltip("The part that bounces.")]
        [SerializeField]
        private RectTransform popRoot;

        [Tooltip("The number / GO text.")]
        [SerializeField]
        private TMP_Text label;

        [Tooltip("The player's pet head, cheering beside the count.")]
        [SerializeField]
        private Image petHead;

        [Tooltip("Seconds the GO! stays before it fades out.")]
        [SerializeField]
        [Range(0.3f, 2f)]
        private float goSeconds = 0.9f;

        private UiPulse _pop;
        private bool _isGo;
        private string _goText;

        public void EditorSetup(CanvasGroup g, RectTransform pop, TMP_Text text, Image head)
        {
            group = g;
            popRoot = pop;
            label = text;
            petHead = head;
        }

        /// <summary>How many counts (3, 2, 1, GO) have been shown since the last reset (for tests).</summary>
        public int CountsShown { get; private set; }

        protected override void OnBind()
        {
            _goText = Ctx.Text("hud.go");
            if (petHead != null)
            {
                petHead.sprite = Ctx.HeadFor(Ctx.Player);
            }

            Ctx.Manager.CountdownTick += HandleTick;
            Ctx.Manager.CountdownGo += HandleGo;
            Hide();
        }

        protected override void OnUnbind()
        {
            Ctx.Manager.CountdownTick -= HandleTick;
            Ctx.Manager.CountdownGo -= HandleGo;
        }

        public override void OnRaceReset()
        {
            CountsShown = 0;
            Hide();
        }

        private void HandleTick(int number)
        {
            _isGo = false;
            label.SetText("{0}", number);
            label.color = number == 3 ? Ctx.Theme.coral : number == 2 ? Ctx.Theme.coinColor : Ctx.Theme.mint;
            Show(0.55f);
        }

        private void HandleGo()
        {
            _isGo = true;
            label.text = _goText;
            label.color = Ctx.Theme.sky;
            Show(goSeconds);
        }

        private void Show(float seconds)
        {
            CountsShown++;
            group.alpha = 1f;
            _pop.Start(seconds);
            Animate();
        }

        private void Hide()
        {
            _pop.Stop();
            group.alpha = 0f;
            popRoot.localScale = Vector3.one;
            if (petHead != null)
            {
                petHead.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private void Update()
        {
            if (!Bound || !_pop.Running)
            {
                return;
            }

            _pop.Tick(Time.deltaTime);
            Animate();
            if (!_pop.Running && _isGo)
            {
                Hide();
            }
        }

        private void Animate()
        {
            float t = _pop.Progress;

            // Pops in big and settles at full size within the first third.
            float s = Mathf.Lerp(1.7f, 1f, UiTween.EaseOutBack(Mathf.Clamp01(t * 3f)));
            popRoot.localScale = new Vector3(s, s, 1f);

            if (petHead != null)
            {
                // A happy wiggle on GO, a little nod on each number.
                float wiggle = _isGo ? Mathf.Sin(t * 30f) * 18f * (1f - t) : Mathf.Sin(t * Mathf.PI) * 6f;
                petHead.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wiggle);
            }

            if (_isGo && t > 0.6f)
            {
                group.alpha = 1f - (t - 0.6f) / 0.4f;
            }
        }
    }
}
