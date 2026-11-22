using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// Turns a progression <see cref="Celebration"/> into a popup (P12): one short line and a
    /// big icon - a new pet, a new cup, a finished album page, a pet level-up, all daily
    /// missions done, or the P-A-W-S letters complete. Shown one after another when the child
    /// is back in the menu.
    /// </summary>
    public static class Celebrations
    {
        public static bool TryBuild(Celebration celebration, MenuContext ctx, out MessageRequest request)
        {
            request = null;
            if (ctx == null || ctx.Strings == null)
            {
                return false;
            }

            LocalizationService strings = ctx.Strings;
            switch (celebration.Kind)
            {
                case CelebrationKind.PetUnlocked:
                {
                    PetDefinition pet = ctx.Pets != null ? ctx.Pets.Find(celebration.Id) : null;
                    string name = pet != null ? strings.Get(pet.NameKey) : celebration.Id;
                    request = new MessageRequest(strings.Get("menu.unlocked").Replace("{name}", name), pet != null ? pet.Icon : ctx.Menu.lockIcon);
                    return true;
                }

                case CelebrationKind.CupUnlocked:
                {
                    CupDefinition cup = ctx.Catalog != null ? ctx.Catalog.FindCup(celebration.Id) : null;
                    string name = cup != null && strings.Has(cup.NameKey) ? strings.Get(cup.NameKey) : cup != null ? cup.DisplayName : celebration.Id;
                    request = new MessageRequest(strings.Get("prog.cup.unlocked").Replace("{name}", name), ctx.Menu.trophy);
                    return true;
                }

                case CelebrationKind.PageComplete:
                {
                    StickerPage page = ctx.Profile.Progression != null && ctx.Profile.Progression.Album != null
                        ? ctx.Profile.Progression.Album.FindPage(celebration.Id) : null;
                    string text = strings.Get("prog.page.complete").Replace("{name}", page != null ? strings.Get(page.nameKey) : celebration.Id);
                    request = new MessageRequest(WithItem(text, celebration.CosmeticId, ctx), page != null && page.icon != null ? page.icon : ctx.Menu.sticker);
                    return true;
                }

                case CelebrationKind.PetLevelUp:
                {
                    PetDefinition pet = ctx.Pets != null ? ctx.Pets.Find(celebration.Id) : null;
                    string text = strings.Get("prog.levelup").Replace("{name}", pet != null ? strings.Get(pet.NameKey) : celebration.Id)
                        .Replace("{level}", celebration.Amount.ToString());
                    request = new MessageRequest(WithItem(text, celebration.CosmeticId, ctx), pet != null ? pet.Icon : ctx.Theme.star);
                    return true;
                }

                case CelebrationKind.AllMissionsDone:
                {
                    float multiplier = ctx.Profile.ScoreMultiplier;
                    request = new MessageRequest(strings.Get("prog.missions.all").Replace("{level}", celebration.Amount.ToString())
                        .Replace("{x}", multiplier.ToString("0.0")), ctx.Theme.star);
                    return true;
                }

                case CelebrationKind.LetterSetComplete:
                    request = new MessageRequest(strings.Get("prog.letters.done").Replace("{coins}", celebration.Amount.ToString()), ctx.Theme.coin);
                    return true;

                default:
                    // Missions show their ticks in the mission panel and on the results screen.
                    return false;
            }
        }

        private static string WithItem(string text, string cosmeticId, MenuContext ctx)
        {
            if (string.IsNullOrEmpty(cosmeticId) || ctx.Cosmetics == null || ctx.Cosmetics.Catalog == null)
            {
                return text;
            }

            CosmeticItemDefinition item = ctx.Cosmetics.Catalog.Find(cosmeticId);
            return item == null ? text : text + "\n" + ctx.Strings.Get("prog.reward.item").Replace("{name}", ctx.Strings.Get(item.NameKey));
        }

        /// <summary>Shows the next queued celebration over the current screen. False when there is none.</summary>
        public static bool ShowNext(ScreenRouter router, MenuContext ctx)
        {
            if (router == null || ctx == null || ctx.Profile == null)
            {
                return false;
            }

            while (ctx.Profile.TryTakeCelebration(out Celebration celebration))
            {
                if (TryBuild(celebration, ctx, out MessageRequest request))
                {
                    EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.Celebrate);
                    router.Push("message", request);
                    return true;
                }
            }

            return false;
        }
    }
}
