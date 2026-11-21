using EdgePals.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// The Results canvas (P10), named the way <see cref="ResultsScreen"/> looks its parts up:
    /// the race page (places on the left, score breakdown on the right, the podium in the open
    /// middle, buttons along the bottom) and the cup page (trophy and cup standings).
    /// </summary>
    internal static class EdgePalsResultsLayout
    {
        public static void Build(MenuFactory m, Transform page, out CurrencyBar currency, out RectTransform[] flyers)
        {
            HudTheme t = m.Theme;
            currency = m.Currency(page, 20f);

            // ----- Race page -----
            RectTransform race = HudFactory.Stretch(page, "Race");
            m.Value(race, "Title", "Results", HudFactory.Top, new Vector2(0f, -95f), new Vector2(900f, 120f), 84f, TextAlignmentOptions.Center,
                t.coinColor);
            RectTransform placings = HudFactory.Rect(race, "Placings", HudFactory.Centre, new Vector2(-640f, 60f), new Vector2(580f, 470f));
            for (int i = 0; i < 4; i++)
            {
                Row(m, placings, "Row" + i, new Vector2(0f, 170f - i * 112f));
            }

            RectTransform breakdown = HudFactory.Rect(race, "Breakdown", HudFactory.Centre, new Vector2(640f, 40f), new Vector2(560f, 560f));
            m.Panel(breakdown, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(560f, 560f));
            var lines = new (string name, Sprite icon, string key)[]
            {
                ("Distance", t.finishFlag, "menu.distance"), ("Coins", t.coin, "menu.coins"), ("Stars", t.star, "menu.stars"),
                ("Style", t.sparkle, "menu.style"), ("Combo", m.Menu.stats[0], "menu.combo"), ("Score", m.Menu.trophy, "menu.score")
            };
            for (int i = 0; i < lines.Length; i++)
            {
                RectTransform line = HudFactory.Rect(breakdown, lines[i].name, HudFactory.Centre, new Vector2(0f, 215f - i * 86f), new Vector2(520f, 80f));
                m.H.Image(line, "Icon", lines[i].icon, HudFactory.Centre, new Vector2(-215f, 0f), new Vector2(70f, 70f));
                TextMeshProUGUI label = m.Label(line, "Label", lines[i].key, HudFactory.Centre, new Vector2(-50f, 0f), new Vector2(250f, 70f), 40f,
                    TextAlignmentOptions.Left, t.darkText);
                label.fontSharedMaterial = t.font.material;
                m.Value(line, "Value", "0", HudFactory.Centre, new Vector2(170f, 0f), new Vector2(180f, 70f), 46f, TextAlignmentOptions.Right, t.coral);
            }

            RectTransform buttons = HudFactory.Stretch(race, "Buttons");
            m.Tile(buttons, "Next", t.play, "menu.nextround", HudFactory.Bottom, new Vector2(-330f, 110f), new Vector2(420f, 160f), t.mint);
            m.Tile(buttons, "Cup", m.Menu.trophy, "menu.cupresults", HudFactory.Bottom, new Vector2(-330f, 110f), new Vector2(420f, 160f), t.coinColor);
            m.Tile(buttons, "Again", t.restart, "menu.again", HudFactory.Bottom, new Vector2(-330f, 110f), new Vector2(420f, 160f), t.sky);
            m.Tile(buttons, "Menu", t.home, "menu.menu", HudFactory.Bottom, new Vector2(170f, 110f), new Vector2(420f, 160f), t.coral);
            Waiting(m, buttons, new Vector2(-330f, 110f));
            EdgePalsProgressionScreens.RewardPanel(m, race);

            // ----- Cup page -----
            RectTransform cup = HudFactory.Stretch(page, "Cup");
            m.Value(cup, "Title", "Sunny Cup", HudFactory.Top, new Vector2(0f, -95f), new Vector2(900f, 120f), 84f, TextAlignmentOptions.Center,
                t.coinColor);
            RectTransform trophy = HudFactory.Rect(cup, "Trophy", HudFactory.Centre, new Vector2(-560f, 40f), new Vector2(500f, 520f));
            m.Panel(trophy, "Panel", HudFactory.Centre, Vector2.zero, new Vector2(500f, 520f));
            m.H.Image(trophy, "Icon", m.Menu.trophy, HudFactory.Centre, new Vector2(0f, 60f), new Vector2(300f, 300f), t.placeColors[0]);
            m.Value(trophy, "Text", "Gold", HudFactory.Centre, new Vector2(0f, -170f), new Vector2(440f, 110f), 80f, TextAlignmentOptions.Center, t.coral);
            RectTransform standings = HudFactory.Rect(cup, "Standings", HudFactory.Centre, new Vector2(420f, 60f), new Vector2(580f, 470f));
            for (int i = 0; i < 4; i++)
            {
                Row(m, standings, "Row" + i, new Vector2(0f, 170f - i * 112f));
            }

            RectTransform cupButtons = HudFactory.Stretch(cup, "Buttons");
            m.Tile(cupButtons, "Again", t.restart, "menu.again", HudFactory.Bottom, new Vector2(-250f, 110f), new Vector2(420f, 160f), t.sky);
            m.Tile(cupButtons, "Menu", t.home, "menu.menu", HudFactory.Bottom, new Vector2(250f, 110f), new Vector2(420f, 160f), t.coral);
            Waiting(m, cupButtons, new Vector2(-250f, 110f));
            cup.gameObject.SetActive(false);

            // ----- Coins flying into the counter (drawn on top) -----
            RectTransform layer = HudFactory.Stretch(page, "Flyers");
            flyers = new RectTransform[10];
            for (int i = 0; i < flyers.Length; i++)
            {
                Image coin = m.H.Image(layer, "F" + i, t.coin, HudFactory.Centre, Vector2.zero, new Vector2(80f, 80f));
                coin.gameObject.SetActive(false);
                flyers[i] = coin.rectTransform;
            }
        }

        /// <summary>One placing row: plate, medal (shape per place) with the number, head, name, value.</summary>
        private static void Row(MenuFactory m, Transform parent, string name, Vector2 position)
        {
            HudTheme t = m.Theme;
            Image plate = m.Panel(parent, name, HudFactory.Centre, position, new Vector2(570f, 100f), t.panelColor);
            m.H.Image(plate.transform, "Medal", t.MedalFor(1), HudFactory.Centre, new Vector2(-235f, 0f), new Vector2(90f, 90f), t.PlaceColor(1));
            m.Value(plate.transform, "Place", "1", HudFactory.Centre, new Vector2(-237f, 2f), new Vector2(70f, 70f), 44f, TextAlignmentOptions.Center,
                t.darkText).fontSharedMaterial = t.font.material;
            m.H.Image(plate.transform, "Head", t.fallbackHead, HudFactory.Centre, new Vector2(-140f, 0f), new Vector2(88f, 88f));
            TextMeshProUGUI who = m.Value(plate.transform, "Name", "Biscuit", HudFactory.Centre, new Vector2(20f, 0f), new Vector2(220f, 80f), 42f,
                TextAlignmentOptions.Left, t.darkText);
            who.fontSharedMaterial = t.font.material;
            m.Value(plate.transform, "Value", "+10", HudFactory.Centre, new Vector2(200f, 0f), new Vector2(150f, 80f), 44f, TextAlignmentOptions.Right,
                t.coral);
        }

        /// <summary>Online (P11): "Waiting for the host..." where the host-only button would be.</summary>
        private static void Waiting(MenuFactory m, Transform parent, Vector2 position)
        {
            Image pill = m.Panel(parent, "Waiting", HudFactory.Bottom, position, new Vector2(420f, 160f));
            TextMeshProUGUI text = m.Value(pill.transform, "Text", "Waiting for the host", HudFactory.Centre, Vector2.zero, new Vector2(380f, 140f), 40f,
                TextAlignmentOptions.Center, m.Theme.darkText);
            text.fontSharedMaterial = m.Theme.font.material;
            text.textWrappingMode = TextWrappingModes.Normal;
            pill.gameObject.SetActive(false);
        }
    }
}
