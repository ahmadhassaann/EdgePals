using EdgePals.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// Trophies (P12): the 3D shelf takes the stage, and a card per cup underneath says which
    /// trophy was won there (icon + word, never colour alone) or how to open the cup.
    /// </summary>
    public sealed class TrophiesScreen : MenuScreen
    {
        private const int Cards = 5;

        protected override void OnAttach()
        {
            Button("Back", () => Router.Back());
        }

        protected override void OnShow(object argument)
        {
            Refresh();
        }

        protected override void OnResume()
        {
            Refresh();
        }

        protected override void OnHide()
        {
            if (Ctx.Stage != null && Ctx.Profile.SelectedPet != null)
            {
                Ctx.Stage.ShowHome(Ctx.Profile.SelectedPet.PetId);
            }
        }

        private void Refresh()
        {
            SessionCatalog catalog = Ctx.Catalog;
            if (Ctx.Stage != null)
            {
                Ctx.Stage.ShowTrophies();
                if (Ctx.Stage.Shelf != null)
                {
                    Ctx.Stage.Shelf.Refresh(Ctx.Profile, catalog);
                }
            }

            for (int i = 0; i < Cards; i++)
            {
                Transform card = transform.Find("Cards/Card" + i);
                if (card == null)
                {
                    continue;
                }

                CupDefinition cup = catalog != null && i < catalog.Cups.Count ? catalog.Cups[i] : null;
                card.gameObject.SetActive(cup != null);
                if (cup == null)
                {
                    continue;
                }

                int best = Ctx.Profile.BestTrophy(cup.CupId);
                bool open = Ctx.Profile.IsCupUnlocked(cup);
                card.Find("Name").GetComponent<TMP_Text>().text = Ctx.Strings.Has(cup.NameKey) ? T(cup.NameKey) : cup.DisplayName;
                card.Find("Tier").GetComponent<TMP_Text>().text = best >= 0 ? T("trophy." + (TrophyTier)best) : open ? T("prog.trophy.none") : T("prog.trophy.locked");
                Image icon = card.Find("Icon").GetComponent<Image>();
                icon.sprite = best >= 0 ? Ctx.Menu.trophy : open ? Ctx.Menu.question : Ctx.Menu.lockIcon;
                icon.color = best == (int)TrophyTier.Gold ? Ctx.Theme.placeColors[0] : best == (int)TrophyTier.Silver ? Ctx.Theme.placeColors[1]
                    : best == (int)TrophyTier.Bronze ? Ctx.Theme.placeColors[2] : best == (int)TrophyTier.Ribbon ? Ctx.Theme.mint : Color.white;
            }
        }
    }
}
