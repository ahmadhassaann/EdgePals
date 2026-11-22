using EdgePals.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The main menu's "Today" panel (P12): the three daily missions with icon, short text,
    /// progress and a tick; the Paw Level (score bonus from finishing all three); the P-A-W-S
    /// letters found; and the daily gift button. Nothing here ever counts down or nags.
    /// </summary>
    public sealed class MissionPanel : MonoBehaviour
    {
        private const int Rows = MissionPool.PerDay;
        private static readonly string[] LetterText = { "P", "A", "W", "S" };

        private readonly Image[] _icons = new Image[Rows];
        private readonly TMP_Text[] _texts = new TMP_Text[Rows];
        private readonly TMP_Text[] _progress = new TMP_Text[Rows];
        private readonly GameObject[] _ticks = new GameObject[Rows];
        private readonly Image[] _letterDiscs = new Image[4];
        private TMP_Text _pawLevel;
        private HudButton _gift;
        private GameObject _giftBadge;
        private MenuContext _ctx;
        private ScreenRouter _router;

        public HudButton GiftButton => _gift;

        public void Bind(MenuContext ctx, ScreenRouter router)
        {
            _ctx = ctx;
            _router = router;
            for (int i = 0; i < Rows; i++)
            {
                Transform row = transform.Find("Row" + i);
                if (row == null)
                {
                    continue;
                }

                _icons[i] = row.Find("Icon")?.GetComponent<Image>();
                _texts[i] = row.Find("Text")?.GetComponent<TMP_Text>();
                _progress[i] = row.Find("Progress")?.GetComponent<TMP_Text>();
                _ticks[i] = row.Find("Tick")?.gameObject;
            }

            for (int i = 0; i < 4; i++)
            {
                _letterDiscs[i] = transform.Find("Letters/L" + i)?.GetComponent<Image>();
                TMP_Text letter = transform.Find("Letters/L" + i + "/Text")?.GetComponent<TMP_Text>();
                if (letter != null)
                {
                    letter.text = LetterText[i];
                }
            }

            _pawLevel = transform.Find("PawLevel")?.GetComponent<TMP_Text>();
            _gift = transform.Find("Gift")?.GetComponent<HudButton>();
            _giftBadge = transform.Find("Gift/Art/New")?.gameObject;
            if (_gift != null)
            {
                _gift.Clicked -= OpenGift;
                _gift.Clicked += OpenGift;
            }
        }

        public void Refresh()
        {
            if (_ctx == null || _ctx.Profile == null)
            {
                return;
            }

            ProfileService profile = _ctx.Profile;
            bool any = profile.Progression != null && profile.MissionCount > 0;
            gameObject.SetActive(any);
            if (!any)
            {
                return;
            }

            for (int i = 0; i < Rows; i++)
            {
                MissionDefinition mission = profile.Mission(i, out int progress, out bool done);
                if (_texts[i] == null)
                {
                    continue;
                }

                _texts[i].transform.parent.gameObject.SetActive(mission != null);
                if (mission == null)
                {
                    continue;
                }

                _texts[i].text = _ctx.Strings.Get(mission.TextKey).Replace("{0}", mission.Target.ToString());
                if (_progress[i] != null)
                {
                    _progress[i].SetText("{0}/{1}", progress, mission.Target);
                    _progress[i].gameObject.SetActive(!done);
                }

                if (_ticks[i] != null)
                {
                    _ticks[i].SetActive(done);
                }

                if (_icons[i] != null)
                {
                    _icons[i].sprite = IconFor(mission.Kind);
                }
            }

            for (int i = 0; i < 4; i++)
            {
                if (_letterDiscs[i] != null)
                {
                    bool found = (profile.LettersFound & (1 << i)) != 0 || profile.LetterSetDoneThisWeek;
                    _letterDiscs[i].color = found ? _ctx.Theme.coinColor : new Color(1f, 1f, 1f, 0.35f);
                }
            }

            if (_pawLevel != null)
            {
                _pawLevel.text = _ctx.Strings.Get("prog.pawlevel").Replace("{level}", profile.PawLevel.ToString())
                    .Replace("{x}", profile.ScoreMultiplier.ToString("0.0"));
            }

            if (_giftBadge != null)
            {
                _giftBadge.SetActive(profile.GiftAvailable);
            }
        }

        private Sprite IconFor(MissionKind kind)
        {
            HudTheme t = _ctx.Theme;
            MenuTheme m = _ctx.Menu;
            switch (kind)
            {
                case MissionKind.Jumps: return m.gestures[1];
                case MissionKind.Slides: return m.gestures[2];
                case MissionKind.CollectCoins: return t.coin;
                case MissionKind.UsePowerUps: return t.shield;
                case MissionKind.FinishTopTwo: return t.MedalFor(2);
                case MissionKind.PerfectActions: return t.sparkle;
                case MissionKind.CupRoundInWorld: return m.trophy;
                case MissionKind.CollectStars: return t.star;
                case MissionKind.NearMisses: return t.sparkle;
                default: return t.finishFlag;
            }
        }

        /// <summary>Opens today's gift, or shows what tomorrow's will be (gifts are never a surprise box).</summary>
        private void OpenGift()
        {
            ProfileService profile = _ctx.Profile;
            DailyGift gift = profile.TodaysGift;
            if (gift == null)
            {
                return;
            }

            string text;
            if (profile.OpenGift())
            {
                EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.Gift);
                bool sticker = !string.IsNullOrEmpty(gift.stickerId) && profile.HasSticker(gift.stickerId);
                text = _ctx.Strings.Get(sticker ? "prog.gift.sticker" : "prog.gift.coins").Replace("{coins}", gift.coins.ToString());
            }
            else
            {
                text = _ctx.Strings.Get("prog.gift.tomorrow");
            }

            _router.Push("message", new MessageRequest(text, _ctx.Menu.gift != null ? _ctx.Menu.gift : _ctx.Theme.coin));
            Refresh();
        }
    }
}
