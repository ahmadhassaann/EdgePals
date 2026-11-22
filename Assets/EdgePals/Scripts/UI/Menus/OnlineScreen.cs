using EdgePals.Network;
using TMPro;

namespace EdgePals.UI
{
    /// <summary>
    /// Multiplayer home (P11): Host a room, Join a friend's room by its word code, or Quick
    /// Race with anyone. Only reachable once a parent has switched online play on. Nothing
    /// connects until one of the three is tapped.
    /// </summary>
    public sealed class OnlineScreen : MenuScreen
    {
        private HudButton _host;
        private HudButton _join;
        private HudButton _quick;
        private TMP_Text _status;
        private NetworkService _net;
        private bool _openLobby;

        protected override void OnAttach()
        {
            _host = Button("Buttons/Host", Host);
            _join = Button("Buttons/Join", () => Router.Push("join"));
            _quick = Button("Buttons/Quick", Quick);
            Button("Back", () => Router.Back());
            _status = Part<TMP_Text>("Status");
        }

        protected override void OnShow(object argument)
        {
            Listen();
        }

        protected override void OnResume()
        {
            Listen();
        }

        protected override void OnHide()
        {
            if (_net != null)
            {
                _net.StateChanged -= HandleState;
            }
        }

        public override bool OnBack()
        {
            if (_net != null && _net.State == NetState.Connecting)
            {
                _net.Leave();
            }

            return false;
        }

        private void Listen()
        {
            _net = NetworkService.Ensure();
            _net.StateChanged -= HandleState;
            _net.StateChanged += HandleState;
            _openLobby = _net.Room != null;
            Refresh();
        }

        public void Host()
        {
            NetworkService.Ensure().Host(RoomCode.Random(new System.Random()), false);
            Refresh();
        }

        public void Quick()
        {
            NetworkService.Ensure().Quick();
            Refresh();
        }

        private void HandleState(NetState state)
        {
            if (state == NetState.InRoom && Router.Top == this)
            {
                Router.Push("lobby");
                return;
            }

            if (state == NetState.Failed && Router.Top == this)
            {
                Router.Push("message", new MessageRequest(T(string.IsNullOrEmpty(_net.LastErrorKey) ? "net.error.join" : _net.LastErrorKey), Ctx.Menu.friends));
            }

            Refresh();
        }

        protected override void Update()
        {
            base.Update();

            // Back in a room after a race: open the lobby (outside the router's own show/resume).
            if (_openLobby && Router != null && Router.Top == this)
            {
                _openLobby = false;
                if (_net != null && _net.Room != null)
                {
                    Router.Push("lobby");
                }
            }
        }

        private void Refresh()
        {
            bool busy = _net != null && _net.State == NetState.Connecting;
            _host.Interactable = !busy;
            _join.Interactable = !busy;
            _quick.Interactable = !busy;
            if (_status != null)
            {
                _status.text = busy ? T("net.connecting") : _net.RelayAvailable ? T("net.mode.online") : T("net.mode.local");
            }
        }
    }
}
