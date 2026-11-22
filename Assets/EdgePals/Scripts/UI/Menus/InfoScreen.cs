using TMPro;

namespace EdgePals.UI
{
    /// <summary>
    /// A simple screen with a title, fixed (localized) content and a Back button: How to play
    /// (gesture icons + short lines) and Credits (licences, from Assets/ThirdParty/LICENSES.md,
    /// in a scroll view).
    /// </summary>
    public sealed class InfoScreen : MenuScreen
    {
        protected override void OnAttach()
        {
            Button("Back", () => Router.Back());
        }

        protected override void OnShow(object argument)
        {
            // The credits text comes from the licences file, not the string tables.
            if (ScreenId == "credits" && Ctx.Credits != null)
            {
                TMP_Text body = Part<TMP_Text>("Scroll/Viewport/Content/Body");
                if (body != null)
                {
                    body.text = T("menu.credits.thanks") + "\n\n" + Ctx.Credits.text;
                }
            }
        }
    }
}
