using EdgePals.Core;
using EdgePals.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// "FINISH!" banner with the place the player took (medal + words), and a burst of
    /// confetti from a fixed pool. The amount of confetti follows the device tier (Low draws
    /// fewer pieces); first place gets the full burst. In Endless the banner says how far the
    /// pet ran instead.
    /// </summary>
    public sealed class FinishWidget : HudWidget
    {
        [Tooltip("Banner group, hidden until the finish.")]
        [SerializeField]
        private CanvasGroup banner;

        [Tooltip("The part that drops in and bounces.")]
        [SerializeField]
        private RectTransform bannerRoot;

        [Tooltip("'FINISH!'.")]
        [SerializeField]
        private TMP_Text titleText;

        [Tooltip("'2nd place!' / '850 m!'.")]
        [SerializeField]
        private TMP_Text placeText;

        [Tooltip("Medal for the place (hidden in Endless).")]
        [SerializeField]
        private Image medal;

        [Tooltip("Layer the confetti falls in.")]
        [SerializeField]
        private RectTransform confettiLayer;

        [Tooltip("Pooled confetti pieces, inactive at start.")]
        [SerializeField]
        private Image[] confetti = new Image[0];

        [Tooltip("Pieces used on Low / Medium / High devices.")]
        [SerializeField]
        private int[] piecesPerTier = { 24, 40, 60 };

        [Tooltip("Seconds the confetti falls for.")]
        [SerializeField]
        [Range(1f, 5f)]
        private float confettiSeconds = 2.8f;

        private struct Piece
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Spin;
            public float Angle;
        }

        private Piece[] _pieces = new Piece[0];
        private Color[] _colours = new Color[0];
        private int _active;
        private float _confettiTime = -1f;
        private UiPulse _drop;
        private bool _shown;

        public void EditorSetup(CanvasGroup group, RectTransform root, TMP_Text title, TMP_Text place, Image medalImage,
            RectTransform layer, Image[] pool)
        {
            banner = group;
            bannerRoot = root;
            titleText = title;
            placeText = place;
            medal = medalImage;
            confettiLayer = layer;
            confetti = pool;
        }

        /// <summary>Whether the finish banner has been shown (for tests).</summary>
        public bool Shown => _shown;

        protected override void OnBind()
        {
            _pieces = new Piece[confetti.Length];
            _colours = new[] { Ctx.Theme.coral, Ctx.Theme.coinColor, Ctx.Theme.mint, Ctx.Theme.sky, Ctx.Theme.lavender };
            Ctx.Manager.RacerFinished += HandleFinished;
            Ctx.Manager.RaceCompleted += HandleCompleted;
            OnRaceReset();
        }

        protected override void OnUnbind()
        {
            Ctx.Manager.RacerFinished -= HandleFinished;
            Ctx.Manager.RaceCompleted -= HandleCompleted;
        }

        public override void OnRaceReset()
        {
            _shown = false;
            banner.alpha = 0f;
            _drop.Stop();
            _confettiTime = -1f;
            for (int i = 0; i < confetti.Length; i++)
            {
                confetti[i].gameObject.SetActive(false);
            }
        }

        private void HandleFinished(RaceParticipant participant, int place)
        {
            if (participant != Ctx.Player || _shown)
            {
                return;
            }

            titleText.text = Ctx.Text("hud.finish");
            placeText.text = Ctx.Text(place == 1 ? "hud.finish.1" : place == 2 ? "hud.finish.2"
                : place == 3 ? "hud.finish.3" : "hud.finish.4");
            medal.enabled = true;
            medal.sprite = Ctx.Theme.MedalFor(place);
            medal.color = Ctx.Theme.PlaceColor(place);
            Show(place == 1 ? 1f : 0.6f);
        }

        /// <summary>Endless has no finish line: celebrate the distance when the run ends.</summary>
        private void HandleCompleted(RaceResults results)
        {
            if (_shown || results == null || !results.IsEndless)
            {
                return;
            }

            titleText.text = Ctx.Text("hud.greatrun");
            placeText.SetText(Ctx.Text("hud.metres"), Mathf.FloorToInt(Ctx.Player.DistanceTravelled));
            medal.enabled = false;
            Show(0.6f);
        }

        private void Show(float confettiShare)
        {
            _shown = true;
            banner.alpha = 1f;
            _drop.Start(0.6f);
            StartConfetti(confettiShare);
        }

        private void StartConfetti(float share)
        {
            int tier = Mathf.Clamp((int)Ctx.Tier, 0, piecesPerTier.Length - 1);
            _active = Mathf.Min(confetti.Length, Mathf.RoundToInt(piecesPerTier[tier] * share));
            Rect area = confettiLayer.rect;
            Color[] colours = _colours;
            Sprite[] shapes = Ctx.Theme.confetti;
            for (int i = 0; i < _active; i++)
            {
                // Deterministic per piece (no global Random in the race scene).
                float a = Hash01(i * 3 + 1);
                float b = Hash01(i * 3 + 2);
                float c = Hash01(i * 3 + 3);
                _pieces[i].Position = new Vector2(Mathf.Lerp(area.xMin, area.xMax, a), area.yMax + 20f + b * 120f);
                _pieces[i].Velocity = new Vector2((c - 0.5f) * 300f, -320f - b * 280f);
                _pieces[i].Spin = (a - 0.5f) * 720f;
                _pieces[i].Angle = c * 360f;
                Image piece = confetti[i];
                piece.gameObject.SetActive(true);
                piece.color = colours[i % colours.Length];
                if (shapes != null && shapes.Length > 0)
                {
                    piece.sprite = shapes[i % shapes.Length];
                }
            }

            _confettiTime = 0f;
        }

        private static float Hash01(int n)
        {
            unchecked
            {
                uint x = (uint)n * 747796405u + 2891336453u;
                x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_drop.Running)
            {
                _drop.Tick(dt);
                float t = _drop.Progress;
                bannerRoot.anchoredPosition = new Vector2(0f, Mathf.Lerp(300f, 0f, UiTween.EaseOutBack(t, 2.2f)));
                float s = UiTween.Bounce(t, 1.15f);
                bannerRoot.localScale = new Vector3(s, s, 1f);
            }

            if (_confettiTime < 0f)
            {
                return;
            }

            _confettiTime += dt;
            bool done = _confettiTime >= confettiSeconds;
            for (int i = 0; i < _active; i++)
            {
                if (done)
                {
                    confetti[i].gameObject.SetActive(false);
                    continue;
                }

                // Gentle gravity with flutter, like paper.
                _pieces[i].Velocity.y = Mathf.Max(_pieces[i].Velocity.y - 260f * dt, -520f);
                _pieces[i].Position += new Vector2(
                    _pieces[i].Velocity.x * dt + Mathf.Sin((_confettiTime + i) * 4f) * 60f * dt,
                    _pieces[i].Velocity.y * dt);
                _pieces[i].Angle += _pieces[i].Spin * dt;
                RectTransform rect = confetti[i].rectTransform;
                rect.anchoredPosition = _pieces[i].Position;
                rect.localRotation = Quaternion.Euler(0f, 0f, _pieces[i].Angle);
            }

            if (done)
            {
                _confettiTime = -1f;
            }
        }
    }
}
