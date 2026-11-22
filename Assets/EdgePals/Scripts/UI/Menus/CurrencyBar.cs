using EdgePals.Core;
using EdgePals.Progression;
using TMPro;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Paw Coin and star counters (top-right of the menus). Follows the profile; the results
    /// screen can hold it at an older value and let it count up as rewards fly in.
    /// </summary>
    public sealed class CurrencyBar : MonoBehaviour
    {
        [Tooltip("Coin count.")]
        [SerializeField]
        private TMP_Text coins;

        [Tooltip("Star count.")]
        [SerializeField]
        private TMP_Text stars;

        [Tooltip("The coin icon (bounces when coins land).")]
        [SerializeField]
        private RectTransform coinIcon;

        private ProfileService _profile;
        private float _shownCoins = -1f;
        private int _targetCoins;
        private int _shownStars = -1;
        private bool _held;
        private UiPulse _bounce;

        public RectTransform CoinIcon => coinIcon;

        public int ShownCoins => Mathf.RoundToInt(_shownCoins);

        public void EditorSetup(TMP_Text coinText, TMP_Text starText, RectTransform icon)
        {
            coins = coinText;
            stars = starText;
            coinIcon = icon;
        }

        private void OnEnable()
        {
            if (_profile == null && ServiceLocator.TryGet(out _profile))
            {
                _profile.Changed += Refresh;
            }

            Refresh();
        }

        private void OnDestroy()
        {
            if (_profile != null)
            {
                _profile.Changed -= Refresh;
            }
        }

        /// <summary>Shows <paramref name="coinValue"/> and stops following the profile until <see cref="CountUp"/>.</summary>
        public void Hold(int coinValue)
        {
            _held = true;
            _shownCoins = coinValue;
            _targetCoins = coinValue;
            coins.SetText("{0}", coinValue);
        }

        /// <summary>Adds coins to the shown value with a count-up and a bounce (a reward landed).</summary>
        public void CountUp(int amount)
        {
            _targetCoins += amount;
            _bounce.Start(0.3f);
        }

        /// <summary>Back to following the profile.</summary>
        public void Release()
        {
            _held = false;
            Refresh();
        }

        public void Refresh()
        {
            if (_profile == null)
            {
                return;
            }

            if (!_held)
            {
                _targetCoins = _profile.Coins;
                if (_shownCoins < 0f)
                {
                    _shownCoins = _targetCoins;
                    coins.SetText("{0}", _targetCoins);
                }
            }

            if (_profile.Stars != _shownStars)
            {
                _shownStars = _profile.Stars;
                stars.SetText("{0}", _shownStars);
            }
        }

        private void Update()
        {
            if (Mathf.Abs(_shownCoins - _targetCoins) > 0.01f)
            {
                int before = Mathf.RoundToInt(_shownCoins);
                float speed = Mathf.Max(30f, Mathf.Abs(_targetCoins - _shownCoins) * 6f);
                _shownCoins = Mathf.MoveTowards(_shownCoins, _targetCoins, speed * Time.unscaledDeltaTime);
                int after = Mathf.RoundToInt(_shownCoins);
                if (after != before)
                {
                    coins.SetText("{0}", after);
                }
            }

            if (_bounce.Running && coinIcon != null)
            {
                _bounce.Tick(Time.unscaledDeltaTime);
                float s = UiTween.Bounce(_bounce.Progress, 1.3f);
                coinIcon.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
