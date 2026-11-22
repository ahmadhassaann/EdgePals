using EdgePals.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The splash and loading screen (P10): the EdgePals logo bouncing, and a pet head hopping
    /// along a loading bar as the scene loads. Lives on the bootstrap object, so it covers every
    /// scene change (menu to race, race to results and back), and shows for at least a moment
    /// so it never just flickers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingOverlay : MonoBehaviour
    {
        [Tooltip("The whole overlay (alpha fades in and out).")]
        [SerializeField]
        private CanvasGroup group;

        [Tooltip("The logo (bounces).")]
        [SerializeField]
        private RectTransform logo;

        [Tooltip("Bar fill (Image Filled, Horizontal).")]
        [SerializeField]
        private Image barFill;

        [Tooltip("The bar the runner moves along.")]
        [SerializeField]
        private RectTransform bar;

        [Tooltip("The pet head running along the bar.")]
        [SerializeField]
        private RectTransform runner;

        [Tooltip("'Loading...' text.")]
        [SerializeField]
        private TMP_Text label;

        [Tooltip("Shortest time the overlay stays up, seconds.")]
        [SerializeField]
        [Range(0f, 3f)]
        private float minimumSeconds = 0.8f;

        private ISceneLoadService _loader;
        private float _progress;
        private float _shownProgress;
        private float _visibleFor;
        private bool _loading;
        private float _time;

        public bool IsShowing => group != null && group.alpha > 0.01f;

        public void EditorSetup(CanvasGroup canvasGroup, RectTransform logoRect, Image fill, RectTransform barRect, RectTransform runnerRect,
            TMP_Text text)
        {
            group = canvasGroup;
            logo = logoRect;
            barFill = fill;
            bar = barRect;
            runner = runnerRect;
            label = text;
        }

        private void Start()
        {
            // The very first load (Bootstrap -> menu) starts before this exists: show the splash anyway.
            _loading = true;
            _progress = 0f;
            group.alpha = 1f;
            group.blocksRaycasts = true;
            if (ServiceLocator.TryGet(out _loader))
            {
                _loader.SceneLoadStarted += HandleStarted;
                _loader.SceneLoadProgress += HandleProgress;
                _loader.SceneLoadCompleted += HandleCompleted;
                _loading = _loader.IsLoading;
            }

            if (ServiceLocator.TryGet(out LocalizationService strings) && label != null)
            {
                label.text = strings.Get("menu.loading");
            }
        }

        private void OnDestroy()
        {
            if (_loader != null)
            {
                _loader.SceneLoadStarted -= HandleStarted;
                _loader.SceneLoadProgress -= HandleProgress;
                _loader.SceneLoadCompleted -= HandleCompleted;
            }
        }

        private void HandleStarted(SceneId scene)
        {
            _loading = true;
            _progress = 0f;
            _shownProgress = 0f;
            _visibleFor = 0f;
            group.blocksRaycasts = true;
            if (ServiceLocator.TryGet(out LocalizationService strings) && label != null)
            {
                label.text = strings.Get("menu.loading");
            }
        }

        private void HandleProgress(float progress)
        {
            _progress = Mathf.Clamp01(progress);
        }

        private void HandleCompleted(SceneId scene)
        {
            _progress = 1f;
            _loading = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _time += dt;
            bool wantVisible = _loading || _visibleFor < minimumSeconds || _shownProgress < 0.99f;
            if (group.alpha > 0f || wantVisible)
            {
                _visibleFor += dt;
                _shownProgress = Mathf.MoveTowards(_shownProgress, _loading ? Mathf.Min(_progress, 0.9f) : 1f, dt * 1.5f);
            }

            float targetAlpha = wantVisible ? 1f : 0f;
            if (!Mathf.Approximately(group.alpha, targetAlpha))
            {
                group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, dt * 4f);
                group.blocksRaycasts = group.alpha > 0.5f;
            }

            if (group.alpha <= 0f)
            {
                return;
            }

            float bounce = 1f + Mathf.Abs(Mathf.Sin(_time * 3f)) * 0.06f;
            logo.localScale = new Vector3(bounce, bounce, 1f);
            barFill.fillAmount = _shownProgress;
            float width = bar.rect.width;
            float hop = Mathf.Abs(Mathf.Sin(_time * 10f)) * 18f;
            runner.anchoredPosition = new Vector2(-width * 0.5f + width * _shownProgress, 40f + hop);
            runner.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_time * 10f) * 8f);
        }
    }
}
