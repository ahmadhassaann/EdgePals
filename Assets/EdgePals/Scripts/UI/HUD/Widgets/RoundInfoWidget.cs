using System.Collections.Generic;
using EdgePals.Race;
using EdgePals.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Grand Prix only: "Round 2/3" and the cup points so far, one small row per pet (place,
    /// head, points), the player's row highlighted with a plate and a bigger head. Built once
    /// at bind: the cup table only changes between races.
    /// </summary>
    public sealed class RoundInfoWidget : HudWidget
    {
        [Tooltip("Whole widget; hidden outside a cup.")]
        [SerializeField]
        private GameObject root;

        [Tooltip("'Round 2/3'.")]
        [SerializeField]
        private TMP_Text roundText;

        [Tooltip("The standings table; hidden before the first round has been scored.")]
        [SerializeField]
        private GameObject table;

        [Tooltip("Rows, top to bottom: each has a plate Image with children Place (TMP), Head (Image), Points (TMP).")]
        [SerializeField]
        private Image[] rows = new Image[0];

        public void EditorSetup(GameObject group, TMP_Text round, GameObject standings, Image[] standingRows)
        {
            root = group;
            roundText = round;
            table = standings;
            rows = standingRows;
        }

        protected override void OnBind()
        {
            RaceSession session = Ctx.Session;
            bool cup = session != null && session.Mode == GameModeType.Cup && session.Cup != null;
            root.SetActive(cup);
            if (!cup)
            {
                return;
            }

            roundText.SetText(Ctx.Text("hud.round"), session.RoundIndex + 1, session.RoundCount);

            IReadOnlyList<CupEntry> ranked = session.Standings.Ranked;
            bool scored = session.Standings.RoundsPlayed > 0 && ranked.Count > 0;
            table.SetActive(scored);
            if (!scored)
            {
                return;
            }

            IReadOnlyList<RaceParticipant> field = Ctx.Manager.Participants;
            for (int i = 0; i < rows.Length; i++)
            {
                bool used = i < ranked.Count;
                rows[i].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                CupEntry entry = ranked[i];
                Transform row = rows[i].transform;
                row.GetChild(0).GetComponent<TMP_Text>().SetText("{0}", i + 1);
                Image head = row.GetChild(1).GetComponent<Image>();
                head.sprite = entry.RacerId >= 0 && entry.RacerId < field.Count
                    ? Ctx.HeadFor(field[entry.RacerId])
                    : Ctx.Theme.fallbackHead;
                head.rectTransform.localScale = entry.IsPlayer ? new Vector3(1.25f, 1.25f, 1f) : Vector3.one;
                row.GetChild(2).GetComponent<TMP_Text>().SetText("{0}", entry.Points);
                rows[i].color = entry.IsPlayer ? Ctx.Theme.coinColor : Ctx.Theme.panelColor;
            }
        }
    }
}
