using EdgePals.Data;
using EdgePals.Network;
using EdgePals.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The room (P11): the word code to share, four places (each child's pet, generated
    /// nickname, Ready tick and last emote; computer pets fill the rest at the start), pet
    /// arrows, Ready, four preset emotes, and - for the host - Cup or One Race, which cup or
    /// track, bot difficulty and Start. Quick Race rooms start by themselves.
    /// </summary>
    public sealed class LobbyScreen : MenuScreen
    {
        private const int Slots = OnlineRoom.Slots;

        private readonly Image[] _heads = new Image[Slots];
        private readonly TMP_Text[] _names = new TMP_Text[Slots];
        private readonly GameObject[] _ready = new GameObject[Slots];
        private readonly Image[] _emotes = new Image[Slots];
        private readonly GameObject[] _you = new GameObject[Slots];
        private readonly Emote[] _shownEmotes = new Emote[Slots];

        private TMP_Text _code;
        private TMP_Text _wait;
        private TMP_Text _choice;
        private TMP_Text _countdown;
        private HudButton _ready0;
        private HudButton _mode;
        private HudButton _difficulty;
        private HudButton _start;
        private HudButton _prevChoice;
        private HudButton _nextChoice;
        private HudButton _prevPet;
        private HudButton _nextPet;
        private NetworkService _net;
        private OnlineRoom _room;
        private int _shownSeconds = -1;

        protected override void OnAttach()
        {
            for (int i = 0; i < Slots; i++)
            {
                string card = "Cards/Card" + i;
                _heads[i] = Part<Image>(card + "/Head");
                _names[i] = Part<TMP_Text>(card + "/Name");
                _ready[i] = Part<Transform>(card + "/Ready")?.gameObject;
                _emotes[i] = Part<Image>(card + "/Emote");
                _you[i] = Part<Transform>(card + "/You")?.gameObject;
            }

            _code = Part<TMP_Text>("Code");
            _wait = Part<TMP_Text>("Waiting");
            _choice = Part<TMP_Text>("Host/Choice");
            _countdown = Part<TMP_Text>("Countdown");
            _prevPet = Button("Pet/Prev", () => _room?.CyclePet(-1));
            _nextPet = Button("Pet/Next", () => _room?.CyclePet(1));
            _ready0 = Button("ReadyButton", ToggleReady);
            _mode = Button("Host/Mode", ToggleMode);
            _prevChoice = Button("Host/Prev", () => _room?.CycleChoice(-1));
            _nextChoice = Button("Host/Next", () => _room?.CycleChoice(1));
            _difficulty = Button("Host/Difficulty", CycleDifficulty);
            _start = Button("Start", () => _room?.StartRace());
            Button("Emotes/Wave", () => _room?.SendEmote(Emote.Wave));
            Button("Emotes/Heart", () => _room?.SendEmote(Emote.Heart));
            Button("Emotes/ThumbsUp", () => _room?.SendEmote(Emote.ThumbsUp));
            Button("Emotes/Laugh", () => _room?.SendEmote(Emote.Laugh));
            Button("Back", AskLeave);
        }

        protected override void OnShow(object argument)
        {
            Bind();
        }

        protected override void OnResume()
        {
            Bind();
        }

        protected override void OnHide()
        {
            Unbind();
        }

        public override bool OnBack()
        {
            if (_room == null)
            {
                // No room any more: a plain step back.
                return false;
            }

            AskLeave();
            return true;
        }

        private void Bind()
        {
            Unbind();
            _net = NetworkService.Ensure();
            _room = _net.Room;
            _net.StateChanged += HandleState;
            if (_room == null)
            {
                // Never navigate from inside a show/resume (the router is mid-change);
                // Update closes this screen on its next frame.
                return;
            }

            _room.Changed += Refresh;
            Refresh();
        }

        private void Unbind()
        {
            if (_net != null)
            {
                _net.StateChanged -= HandleState;
            }

            if (_room != null)
            {
                _room.Changed -= Refresh;
            }

            _room = null;
        }

        private void AskLeave()
        {
            Router.Push("confirm", new ConfirmRequest("net.leave.ask", Ctx.Menu.cross, Leave));
        }

        private void Leave()
        {
            Unbind();
            if (_net != null)
            {
                _net.Leave();
            }

            Router.Pop();
        }

        private void HandleState(NetState state)
        {
            if (state != NetState.Offline || !gameObject.activeInHierarchy)
            {
                return;
            }

            // The host closed the room (or the connection dropped).
            Unbind();
            Router.Home();
            Router.Push("message", new MessageRequest(T("net.roomclosed"), Ctx.Menu.friends));
        }

        private void ToggleReady()
        {
            if (_room == null)
            {
                return;
            }

            int me = _room.LocalSlot;
            _room.SetReady(me < 0 || !_room.Slot(me).Ready);
        }

        private void ToggleMode()
        {
            _room?.SetMode(_room.Config.Mode == RoomMode.Cup ? RoomMode.SingleRace : RoomMode.Cup);
        }

        private void CycleDifficulty()
        {
            _room?.SetDifficulty((_room.Config.Difficulty + 1) % 3);
        }

        protected override void Update()
        {
            base.Update();
            if (_room == null)
            {
                if (Router != null && Router.Top == this)
                {
                    Router.Pop();
                }

                return;
            }

            // Emotes fade by themselves; the Quick Race countdown ticks.
            for (int i = 0; i < Slots; i++)
            {
                Emote emote = _room.EmoteOf(i);
                if (emote != _shownEmotes[i])
                {
                    ShowEmote(i, emote);
                }
            }

            if (_countdown != null && _room.IsQuick && _room.IsHost)
            {
                int seconds = Mathf.CeilToInt(_room.QuickStartIn);
                if (seconds != _shownSeconds)
                {
                    _shownSeconds = seconds;
                    _countdown.SetText("{0}", seconds);
                }
            }
        }

        private void Refresh()
        {
            if (_room == null)
            {
                return;
            }

            bool host = _room.IsHost;
            bool quick = _room.IsQuick;
            int me = _room.LocalSlot;
            if (_code != null)
            {
                _code.text = _room.Code.ToString();
            }

            PetCatalog pets = OnlineRoom.Pets();
            for (int i = 0; i < Slots; i++)
            {
                LobbySlot slot = _room.Slot(i);
                PetDefinition pet = slot.State != SlotState.Empty && pets != null && slot.Pet < pets.Pets.Count ? pets.Pets[slot.Pet] : null;
                if (_heads[i] != null)
                {
                    _heads[i].sprite = pet != null && pet.Icon != null ? pet.Icon : Ctx.Theme.fallbackHead;
                    _heads[i].color = slot.State == SlotState.Empty ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                }

                if (_names[i] != null)
                {
                    _names[i].text = slot.State == SlotState.Human ? NetWords.Nickname(slot.NickAdjective, slot.NickAnimal, slot.NickNumber)
                        : slot.State == SlotState.Bot ? T("net.bot") : T("net.empty");
                }

                if (_ready[i] != null)
                {
                    _ready[i].SetActive(slot.State == SlotState.Human && slot.Ready);
                }

                if (_you[i] != null)
                {
                    _you[i].SetActive(i == me);
                }
            }

            _prevPet.Interactable = me >= 0;
            _nextPet.Interactable = me >= 0;
            _ready0.gameObject.SetActive(!host && !quick);
            SetLabel(_ready0, T(me >= 0 && _room.Slot(me).Ready ? "net.ready.on" : "net.ready.off"));

            bool canEdit = host && !quick;
            _mode.Interactable = canEdit;
            _prevChoice.gameObject.SetActive(canEdit);
            _nextChoice.gameObject.SetActive(canEdit);
            _difficulty.Interactable = host;
            SetLabel(_mode, T(_room.Config.Mode == RoomMode.Cup ? "net.mode.cup" : "net.mode.single"));
            SetLabel(_difficulty, T(_room.Config.Difficulty == 0 ? "menu.easy" : _room.Config.Difficulty == 1 ? "menu.normal" : "menu.hard"));
            if (_choice != null)
            {
                _choice.text = ChoiceName();
            }

            _start.gameObject.SetActive(host && !quick);
            _start.Interactable = _room.CanStart;
            if (_wait != null)
            {
                _wait.gameObject.SetActive(!host || quick || !_room.EveryoneReady);
                _wait.text = quick ? T("net.quick.wait") : host ? T("net.wait.ready") : T("net.wait.host");
            }

            if (_countdown != null)
            {
                _countdown.gameObject.SetActive(quick && host);
            }
        }

        private string ChoiceName()
        {
            SessionCatalog catalog = OnlineRoom.Catalog();
            if (_room.Config.Mode == RoomMode.Cup)
            {
                if (catalog == null || catalog.Cups.Count == 0)
                {
                    return string.Empty;
                }

                CupDefinition cup = catalog.Cups[Mathf.Clamp(_room.Config.Cup, 0, catalog.Cups.Count - 1)];
                return Ctx.Strings.Has(cup.NameKey) ? T(cup.NameKey) : cup.DisplayName;
            }

            var tracks = OnlineRoom.Tracks();
            if (tracks.Count == 0)
            {
                return string.Empty;
            }

            TrackDefinition track = tracks[Mathf.Clamp(_room.Config.Track, 0, tracks.Count - 1)];
            string key = "track." + track.TrackId;
            return Ctx.Strings.Has(key) ? T(key) : track.DisplayName;
        }

        private void ShowEmote(int slot, Emote emote)
        {
            _shownEmotes[slot] = emote;
            Image image = _emotes[slot];
            if (image == null)
            {
                return;
            }

            image.gameObject.SetActive(emote != Emote.None);
            image.sprite = EmoteSprite(emote);
        }

        private Sprite EmoteSprite(Emote emote)
        {
            switch (emote)
            {
                case Emote.Wave: return Ctx.Menu.hand;
                case Emote.Heart: return Ctx.Theme.heart;
                case Emote.ThumbsUp: return Ctx.Menu.check;
                case Emote.Laugh: return Ctx.Theme.sparkle;
                default: return null;
            }
        }
    }
}
