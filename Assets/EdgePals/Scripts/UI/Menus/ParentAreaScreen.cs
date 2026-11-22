namespace EdgePals.UI
{
    /// <summary>
    /// The parent area (P10), reached only through the adult gate: switch online play on or
    /// off (off until a parent opts in), read how the game treats privacy, and reset all
    /// progress (with a confirm). Online play itself arrives in P11; the switch is already
    /// honoured by the profile.
    /// </summary>
    public sealed class ParentAreaScreen : MenuScreen
    {
        private HudButton _online;

        protected override void OnAttach()
        {
            _online = Button("Online", ToggleOnline);
            HudButton reset = Button("Reset", AskReset);
            Button("Back", () => Router.Back());

            // P17: a build with online play shows its own privacy note (Unity's servers see the
            // device's internet address while online). The release has no online switch at all.
            var privacy = transform.Find("Privacy")?.GetComponent<LocalizedText>();
            if (EdgePals.Core.ReleaseFeatures.OnlinePlay)
            {
                if (privacy != null)
                {
                    privacy.Key = "menu.parent.privacy.online";
                }
            }
            else if (_online != null)
            {
                if (reset != null)
                {
                    ((UnityEngine.RectTransform)reset.transform).anchoredPosition =
                        ((UnityEngine.RectTransform)_online.transform).anchoredPosition;
                }

                _online.gameObject.SetActive(false);
                _online = null;
            }
        }

        protected override void OnShow(object argument)
        {
            Refresh();
        }

        protected override void OnResume()
        {
            Refresh();
        }

        public void ToggleOnline()
        {
            if (!EdgePals.Core.ReleaseFeatures.OnlinePlay)
            {
                return;
            }

            Ctx.Profile.OnlineAllowed = !Ctx.Profile.OnlineAllowed;
            Refresh();
        }

        public void AskReset()
        {
            Router.Push("confirm", new ConfirmRequest("menu.parent.reset.ask", Ctx.Menu.parent, ResetProgress));
        }

        private void ResetProgress()
        {
            Ctx.Profile.ResetProgress();
            Refresh();
        }

        private void Refresh()
        {
            SetLabel(_online, T(Ctx.Profile.OnlineAllowed ? "menu.parent.online.on" : "menu.parent.online.off"));
        }
    }
}
