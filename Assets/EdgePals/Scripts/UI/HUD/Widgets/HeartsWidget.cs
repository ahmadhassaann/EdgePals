using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Endless only: the paw-hearts left. A full heart and an empty one are different sprites
    /// (filled vs outline). The heart just lost gives a little shake.
    /// </summary>
    public sealed class HeartsWidget : HudWidget
    {
        [Tooltip("Whole widget; hidden outside Endless.")]
        [SerializeField]
        private GameObject root;

        [Tooltip("Inactive heart image cloned once per starting heart.")]
        [SerializeField]
        private Image heartTemplate;

        [Tooltip("Distance between clones, in reference pixels (no layout group: nothing re-lays-out at runtime).")]
        [SerializeField]
        private float spacing = 64f;

        private readonly List<Image> _hearts = new List<Image>(5);
        private int _shown = -1;
        private int _lostIndex = -1;
        private UiPulse _shake;
        private Vector2 _lostHome;

        public void EditorSetup(GameObject group, Image template)
        {
            root = group;
            heartTemplate = template;
        }

        protected override void OnBind()
        {
            bool endless = Ctx.Endless != null;
            root.SetActive(endless);
            if (!endless)
            {
                return;
            }

            int count = Mathf.Clamp(Ctx.Endless.StartingHearts, 1, 8);
            for (int i = 0; i < count; i++)
            {
                Image heart = Instantiate(heartTemplate, heartTemplate.transform.parent);
                heart.gameObject.SetActive(true);
                Vector2 home = heartTemplate.rectTransform.anchoredPosition;
                heart.rectTransform.anchoredPosition = home + new Vector2(i * spacing, 0f);
                _hearts.Add(heart);
            }

            Ctx.Endless.HeartsChanged += HandleHearts;
            _shown = -1;
            Show(Ctx.Endless.Hearts > 0 ? Ctx.Endless.Hearts : count);
        }

        protected override void OnUnbind()
        {
            if (Ctx.Endless != null)
            {
                Ctx.Endless.HeartsChanged -= HandleHearts;
            }

            for (int i = 0; i < _hearts.Count; i++)
            {
                if (_hearts[i] != null)
                {
                    Destroy(_hearts[i].gameObject);
                }
            }

            _hearts.Clear();
        }

        private void HandleHearts(int left, int start)
        {
            if (left < _shown && left >= 0 && left < _hearts.Count)
            {
                if (_lostIndex >= 0 && _lostIndex < _hearts.Count)
                {
                    _hearts[_lostIndex].rectTransform.anchoredPosition = _lostHome;
                }

                _lostIndex = left;
                _lostHome = _hearts[left].rectTransform.anchoredPosition;
                _shake.Start(0.5f);
            }

            Show(left);
        }

        private void Show(int left)
        {
            if (left == _shown)
            {
                return;
            }

            _shown = left;
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].sprite = i < left ? Ctx.Theme.heart : Ctx.Theme.heartEmpty;
            }
        }

        private void Update()
        {
            if (!Bound || !_shake.Running || _lostIndex < 0 || _lostIndex >= _hearts.Count)
            {
                return;
            }

            _shake.Tick(Time.deltaTime);
            _hearts[_lostIndex].rectTransform.anchoredPosition =
                _lostHome + new Vector2(UiTween.Shake(_shake.Progress, 10f), 0f);
        }
    }
}
