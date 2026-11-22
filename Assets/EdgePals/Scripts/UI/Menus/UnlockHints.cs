using EdgePals.Progression;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>"How do I get this?" for a locked pet or cup (P12): an icon and a few words with progress.</summary>
    public static class UnlockHints
    {
        public static Sprite Icon(UnlockRule rule, MenuContext ctx)
        {
            switch (rule != null ? rule.condition : UnlockCondition.Free)
            {
                case UnlockCondition.FinishCup: return ctx.Menu.trophy;
                case UnlockCondition.TotalStars: return ctx.Theme.star;
                case UnlockCondition.PetLevel: return ctx.Menu.stats[0];
                case UnlockCondition.StickerPage: return ctx.Menu.sticker;
                default: return ctx.Theme.finishFlag;
            }
        }

        public static string Text(UnlockRule rule, MenuContext ctx)
        {
            if (rule == null)
            {
                return string.Empty;
            }

            ProfileService profile = ctx.Profile;
            int have = Mathf.Min(profile.RuleProgress(rule), profile.RuleTarget(rule));
            int need = profile.RuleTarget(rule);
            switch (rule.condition)
            {
                case UnlockCondition.FinishCup:
                {
                    CupDefinition cup = ctx.Catalog != null ? ctx.Catalog.FindCup(rule.conditionId) : null;
                    string name = cup != null && ctx.Strings.Has(cup.NameKey) ? ctx.Strings.Get(cup.NameKey) : cup != null ? cup.DisplayName : rule.conditionId;
                    return ctx.Strings.Get("menu.cup.locked").Replace("{name}", name);
                }

                case UnlockCondition.TotalStars:
                    return Format(ctx.Strings.Get("menu.unlock.stars"), have, need);
                case UnlockCondition.PetLevel:
                    return Format(ctx.Strings.Get("prog.unlock.level"), have, need);
                case UnlockCondition.StickerPage:
                    return Format(ctx.Strings.Get("prog.unlock.page"), have, need);
                case UnlockCondition.RacesFinished:
                    return Format(ctx.Strings.Get("menu.unlock.races"), have, need);
                default:
                    return string.Empty;
            }
        }

        private static string Format(string pattern, int have, int need)
        {
            return pattern.Replace("{0}", have.ToString()).Replace("{1}", need.ToString());
        }
    }
}
