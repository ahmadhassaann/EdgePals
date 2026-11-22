using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// One menu screen (P10): a prefab under the menu canvas, shown and hidden by the
    /// <see cref="ScreenRouter"/>. Screens never change progression themselves; they call the
    /// services in <see cref="MenuContext"/>. Popups are screens drawn over the one below.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class MenuScreen : MonoBehaviour
    {
        [Tooltip("Id the router knows this screen by, e.g. 'main', 'petselect'.")]
        [SerializeField]
        private string screenId = "screen";

        [Tooltip("Drawn over the screen below instead of replacing it (confirm and message popups).")]
        [SerializeField]
        private bool isPopup;

        private CanvasGroup _group;
        private UiPulse _intro;
        private RectTransform _rect;

        public string ScreenId => screenId;

        public bool IsPopup => isPopup;

        protected ScreenRouter Router { get; private set; }

        protected MenuContext Ctx => Router != null ? Router.Context : null;

        public void EditorSetup(string id, bool popup)
        {
            screenId = id;
            isPopup = popup;
        }

        /// <summary>Called once by the router before the screen is first shown.</summary>
        public void Attach(ScreenRouter router)
        {
            Router = router;
            _group = GetComponent<CanvasGroup>();
            _rect = (RectTransform)transform;
            OnAttach();
        }

        public void Show(object argument)
        {
            gameObject.SetActive(true);
            _intro.Start(0.22f);
            AnimateIntro();
            OnShow(argument);
        }

        public void Hide()
        {
            OnHide();
            gameObject.SetActive(false);
        }

        /// <summary>The screen came back to the top (the one above it closed).</summary>
        public void Resume()
        {
            OnResume();
        }

        /// <summary>Back pressed (button or Android Back). Return true if the screen handled it itself.</summary>
        public virtual bool OnBack()
        {
            return false;
        }

        protected virtual void OnAttach()
        {
        }

        protected abstract void OnShow(object argument);

        protected virtual void OnHide()
        {
        }

        protected virtual void OnResume()
        {
        }

        protected string T(string key)
        {
            return Ctx != null && Ctx.Strings != null ? Ctx.Strings.Get(key) : key;
        }

        /// <summary>
        /// A part of this screen's prefab by path (e.g. "Buttons/Play"). The menu builder names
        /// every part, so screens look them up once in OnAttach instead of wiring dozens of fields.
        /// </summary>
        protected T Part<T>(string path) where T : Component
        {
            Transform child = transform.Find(path);
            T part = child != null ? child.GetComponent<T>() : null;
            if (part == null)
            {
                EdgePals.Utilities.GameLog.Warning("Menu screen '" + screenId + "' has no " + typeof(T).Name + " at '" + path + "'.", this);
            }

            return part;
        }

        /// <summary>A button by path, with its click handler attached.</summary>
        protected HudButton Button(string path, System.Action onClick)
        {
            HudButton button = Part<HudButton>(path);
            if (button != null && onClick != null)
            {
                button.Clicked += onClick;
            }

            return button;
        }

        /// <summary>Sets a button's label text (its child named "Label").</summary>
        protected static void SetLabel(HudButton button, string text)
        {
            if (button == null)
            {
                return;
            }

            Transform named = button.transform.Find("Label");
            TMPro.TMP_Text label = named != null ? named.GetComponent<TMPro.TMP_Text>() : button.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label != null)
            {
                label.text = text;
            }
        }

        protected virtual void Update()
        {
            if (_intro.Running)
            {
                _intro.Tick(Time.unscaledDeltaTime);
                AnimateIntro();
            }
        }

        private void AnimateIntro()
        {
            if (_group == null)
            {
                return;
            }

            float t = _intro.Progress;
            _group.alpha = UiTween.EaseOutCubic(t);
            float s = isPopup ? Mathf.Lerp(0.85f, 1f, UiTween.EaseOutBack(t)) : Mathf.Lerp(0.97f, 1f, UiTween.EaseOutCubic(t));
            _rect.localScale = new Vector3(s, s, 1f);
        }
    }
}
