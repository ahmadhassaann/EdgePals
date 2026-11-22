using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// One star per star on the track: filled when collected, an outline when not (different
    /// sprites, so it never depends on colour). The newest star pops when it fills. Hidden on
    /// tracks without stars.
    /// </summary>
    public sealed class StarWidget : HudWidget
    {
        [Tooltip("Inactive star image cloned once per track star.")]
        [SerializeField]
        private Image starTemplate;

        [Tooltip("Distance between clones, in reference pixels (no layout group: nothing re-lays-out at runtime).")]
        [SerializeField]
        private float spacing = 64f;

        [Tooltip("Shown only when the track has stars.")]
        [SerializeField]
        private GameObject root;

        [Tooltip("Most stars drawn (a longer track still counts correctly; extra stars are not drawn).")]
        [SerializeField]
        [Range(1, 12)]
        private int maxDrawn = 8;

        private readonly List<Image> _stars = new List<Image>(8);
        private int _shown = -1;
        private int _popIndex = -1;
        private UiPulse _pop;

        public void EditorSetup(Image template, GameObject group)
        {
            starTemplate = template;
            root = group;
        }

        /// <summary>Stars shown filled (for tests).</summary>
        public int ShownStars => _shown;

        protected override void OnBind()
        {
            int total = Ctx.Director != null ? Mathf.Min(Ctx.Director.TotalStars, maxDrawn) : 0;
            root.SetActive(total > 0);
            for (int i = 0; i < total; i++)
            {
                Image star = Instantiate(starTemplate, starTemplate.transform.parent);
                star.gameObject.SetActive(true);
                Vector2 home = starTemplate.rectTransform.anchoredPosition;
                star.rectTransform.anchoredPosition = home + new Vector2(i * spacing, 0f);
                _stars.Add(star);
            }

            OnRaceReset();
        }

        protected override void OnUnbind()
        {
            for (int i = 0; i < _stars.Count; i++)
            {
                if (_stars[i] != null)
                {
                    Destroy(_stars[i].gameObject);
                }
            }

            _stars.Clear();
        }

        public override void OnRaceReset()
        {
            _shown = -1;
            _pop.Stop();
            Refresh(0, false);
        }

        private void Refresh(int collected, bool animate)
        {
            if (collected == _shown)
            {
                return;
            }

            if (animate && collected > _shown && collected - 1 < _stars.Count)
            {
                _popIndex = collected - 1;
                _pop.Start(0.5f);
            }

            _shown = collected;
            for (int i = 0; i < _stars.Count; i++)
            {
                bool filled = i < collected;
                _stars[i].sprite = filled ? Ctx.Theme.star : Ctx.Theme.starEmpty;
                _stars[i].rectTransform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (!Bound || Ctx.Director == null)
            {
                return;
            }

            Refresh(Ctx.Director.Stars, true);
            if (_pop.Running && _popIndex >= 0 && _popIndex < _stars.Count)
            {
                _pop.Tick(Time.deltaTime);
                float s = UiTween.Bounce(_pop.Progress, 1.6f);
                _stars[_popIndex].rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
