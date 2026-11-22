using EdgePals.Scoring;
using TMPro;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// The score as a big rolling counter, plus "+40 Perfect!" style popups for the moments
    /// worth celebrating (perfect timing, near misses, stars, power-ups). Popups come from a
    /// fixed pool; the oldest is reused when they all are busy.
    /// </summary>
    public sealed class ScoreWidget : HudWidget
    {
        [Tooltip("The score number.")]
        [SerializeField]
        private TMP_Text scoreText;

        [Tooltip("Pooled popups (TMP texts with a CanvasGroup each), inactive at start.")]
        [SerializeField]
        private TMP_Text[] popups = new TMP_Text[0];

        [Tooltip("How far a popup floats up, in reference pixels.")]
        [SerializeField]
        private float popupRise = 90f;

        [Tooltip("Seconds a popup lives.")]
        [SerializeField]
        [Range(0.4f, 2.5f)]
        private float popupSeconds = 1.1f;

        private struct Popup
        {
            public UiPulse Life;
            public CanvasGroup Group;
            public RectTransform Rect;
            public Vector2 Home;
        }

        private Popup[] _popups = new Popup[0];
        private int _nextPopup;
        private int _target;
        private float _rolling;
        private int _shown = -1;
        private UiPulse _bump;
        private readonly string[] _formats = new string[6];

        public void EditorSetup(TMP_Text score, TMP_Text[] popupTexts)
        {
            scoreText = score;
            popups = popupTexts;
        }

        /// <summary>The score on screen (for tests).</summary>
        public int ShownScore => _shown;

        protected override void OnBind()
        {
            _formats[(int)ScoreAwardKind.Perfect] = Ctx.Text("hud.popup.perfect");
            _formats[(int)ScoreAwardKind.NearMiss] = Ctx.Text("hud.popup.nearmiss");
            _formats[(int)ScoreAwardKind.Star] = Ctx.Text("hud.popup.star");
            _formats[(int)ScoreAwardKind.PowerUp] = Ctx.Text("hud.popup.powerup");

            if (_popups.Length != popups.Length)
            {
                _popups = new Popup[popups.Length];
                for (int i = 0; i < popups.Length; i++)
                {
                    _popups[i].Group = popups[i].GetComponent<CanvasGroup>();
                    _popups[i].Rect = popups[i].rectTransform;
                    _popups[i].Home = popups[i].rectTransform.anchoredPosition;
                }
            }

            if (Ctx.Score != null)
            {
                Ctx.Score.ScoreChanged += HandleScore;
                Ctx.Score.Awarded += HandleAward;
            }

            OnRaceReset();
        }

        protected override void OnUnbind()
        {
            if (Ctx.Score != null)
            {
                Ctx.Score.ScoreChanged -= HandleScore;
                Ctx.Score.Awarded -= HandleAward;
            }
        }

        public override void OnRaceReset()
        {
            _target = 0;
            _rolling = 0f;
            _shown = -1;
            ShowScore(0);
            for (int i = 0; i < _popups.Length; i++)
            {
                _popups[i].Life.Stop();
                popups[i].gameObject.SetActive(false);
            }
        }

        private void HandleScore(int racerId, int score)
        {
            if (racerId == Ctx.PlayerId)
            {
                _target = score;
            }
        }

        private void HandleAward(int racerId, ScoreAwardKind kind, int points)
        {
            if (racerId != Ctx.PlayerId)
            {
                return;
            }

            string format = _formats[(int)kind];
            if (format == null || _popups.Length == 0)
            {
                return;
            }

            int i = _nextPopup;
            _nextPopup = (_nextPopup + 1) % _popups.Length;
            TMP_Text text = popups[i];
            text.gameObject.SetActive(true);
            text.SetText(format, points);
            text.color = kind == ScoreAwardKind.Perfect ? Ctx.Theme.coinColor
                : kind == ScoreAwardKind.NearMiss ? Ctx.Theme.mint
                : kind == ScoreAwardKind.Star ? Ctx.Theme.coinColor
                : Ctx.Theme.lavender;
            _popups[i].Life.Start(popupSeconds);
            _bump.Start(0.25f);
        }

        private void ShowScore(int value)
        {
            if (value == _shown)
            {
                return;
            }

            _shown = value;
            scoreText.SetText("{0}", value);
        }

        private void Update()
        {
            if (!Bound)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_rolling < _target)
            {
                // Fast enough to never lag far behind, slow enough to be seen counting.
                float speed = Mathf.Max(60f, (_target - _rolling) * 8f);
                _rolling = Mathf.Min(_target, _rolling + speed * dt);
                ShowScore((int)_rolling);
            }
            else if (_rolling > _target)
            {
                _rolling = _target;
                ShowScore(_target);
            }

            if (_bump.Running)
            {
                _bump.Tick(dt);
                float s = UiTween.Bounce(_bump.Progress, 1.12f);
                scoreText.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            for (int i = 0; i < _popups.Length; i++)
            {
                if (!_popups[i].Life.Running)
                {
                    continue;
                }

                _popups[i].Life.Tick(dt);
                float t = _popups[i].Life.Progress;
                _popups[i].Rect.anchoredPosition = _popups[i].Home + new Vector2(0f, popupRise * UiTween.EaseOutCubic(t));
                float pop = Mathf.Lerp(0.6f, 1f, UiTween.EaseOutBack(Mathf.Clamp01(t * 4f)));
                _popups[i].Rect.localScale = new Vector3(pop, pop, 1f);
                if (_popups[i].Group != null)
                {
                    _popups[i].Group.alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                }

                if (!_popups[i].Life.Running)
                {
                    popups[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
