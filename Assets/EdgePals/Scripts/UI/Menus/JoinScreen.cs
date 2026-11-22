using EdgePals.Network;
using TMPro;

namespace EdgePals.UI
{
    /// <summary>
    /// Join a friend's room (P11) by tapping its code - never typing: first word from a 4x4
    /// grid, then the animal from a 4x4 grid, then the two digits. The code grows at the top
    /// ("SUNNY - CAT - 4?") and Delete steps back.
    /// </summary>
    public sealed class JoinScreen : MenuScreen
    {
        private const int GridSize = 16;

        private readonly HudButton[] _grid = new HudButton[GridSize];
        private TMP_Text _code;
        private TMP_Text _hint;
        private HudButton _go;
        private HudButton _delete;
        private int _step;
        private int _word1;
        private int _word2;
        private int _tens;
        private int _units;
        private NetworkService _net;

        protected override void OnAttach()
        {
            for (int i = 0; i < GridSize; i++)
            {
                int index = i;
                _grid[i] = Button("Grid/K" + i, () => Pick(index));
            }

            _code = Part<TMP_Text>("Code");
            _hint = Part<TMP_Text>("Hint");
            _go = Button("Go", Join);
            _delete = Button("Delete", Delete);
            Button("Back", () => Router.Back());
        }

        protected override void OnShow(object argument)
        {
            _step = 0;
            Listen();
            Refresh();
        }

        protected override void OnResume()
        {
            Listen();
            Refresh();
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
        }

        /// <summary>A grid key: a word on the first two steps, a digit on the last two.</summary>
        public void Pick(int index)
        {
            switch (_step)
            {
                case 0:
                    _word1 = index;
                    break;
                case 1:
                    _word2 = index;
                    break;
                case 2:
                    if (index < 1 || index > 9)
                    {
                        return;
                    }

                    _tens = index;
                    break;
                case 3:
                    if (index > 9)
                    {
                        return;
                    }

                    _units = index;
                    break;
                default:
                    return;
            }

            _step++;
            Refresh();
        }

        public void Delete()
        {
            if (_step > 0)
            {
                _step--;
                Refresh();
            }
        }

        public RoomCode Code => new RoomCode(_word1, _word2, _tens * 10 + _units);

        public void Join()
        {
            if (_step < 4 || !Code.IsValid)
            {
                return;
            }

            NetworkService.Ensure().Join(Code);
            Refresh();
        }

        private void HandleState(NetState state)
        {
            if (state == NetState.InRoom && Router.Top == this)
            {
                Router.Replace("lobby");
                return;
            }

            if (state == NetState.Failed && Router.Top == this)
            {
                Router.Push("message", new MessageRequest(T(string.IsNullOrEmpty(_net.LastErrorKey) ? "net.error.join" : _net.LastErrorKey), Ctx.Menu.friends));
            }

            Refresh();
        }

        private void Refresh()
        {
            bool busy = _net != null && _net.State == NetState.Connecting;
            for (int i = 0; i < GridSize; i++)
            {
                string text = _step == 0 ? NetWords.CodeAdjectives[i]
                    : _step == 1 ? NetWords.CodeAnimals[i]
                    : i <= 9 ? i.ToString() : string.Empty;
                bool shown = _step < 2 || _step < 4 && i <= 9 && (_step == 3 || i >= 1);
                _grid[i].gameObject.SetActive(shown);
                SetLabel(_grid[i], text);
                _grid[i].Interactable = !busy;
            }

            string w1 = _step > 0 ? NetWords.CodeAdjectives[_word1].ToUpperInvariant() : "?";
            string w2 = _step > 1 ? NetWords.CodeAnimals[_word2].ToUpperInvariant() : "?";
            string n1 = _step > 2 ? _tens.ToString() : "?";
            string n2 = _step > 3 ? _units.ToString() : "?";
            if (_code != null)
            {
                _code.text = w1 + " - " + w2 + " - " + n1 + n2;
            }

            if (_hint != null)
            {
                _hint.text = busy ? T("net.connecting") : T("net.join.step" + _step);
            }

            _go.Interactable = _step >= 4 && !busy;
            _delete.Interactable = _step > 0 && !busy;
        }
    }
}
