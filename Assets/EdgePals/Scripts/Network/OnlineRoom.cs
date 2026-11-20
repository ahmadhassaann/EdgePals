using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.Session;
using EdgePals.Utilities;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace EdgePals.Network
{
    /// <summary>Where a room is between races.</summary>
    public enum RoomPhase : byte
    {
        Lobby = 0,
        Racing = 1
    }

    /// <summary>
    /// One online room (P11): the lobby and everything between races. The host owns the truth -
    /// four places (children and computer pets), each child's pet, outfit, generated nickname
    /// and ready tick, and the race choices - and publishes it to every phone; phones ask the
    /// host for changes. Starting a race, the next cup round and going back to the room are
    /// host commands every phone follows at once. Emotes are the only "talking": four preset
    /// icons, rate-limited. In-race traffic is handled by <see cref="OnlineRace"/>.
    /// </summary>
    public sealed class OnlineRoom : IOnlineFlow
    {
        public const int Slots = OnlineLineup.MaxSlots;
        private const float EmoteCooldown = 2f;
        private const float QuickStartSeconds = 20f;
        private const float StartLeadSeconds = 4f;

        private readonly NetworkService _net;
        private readonly LobbySlot[] _slots = new LobbySlot[Slots];
        private readonly Emote[] _emotes = new Emote[Slots];
        private readonly float[] _emoteTimes = new float[Slots];
        private readonly System.Random _random;
        private RoomConfig _config;
        private float _lastEmoteSent = -10f;
        private float _quickTimer = QuickStartSeconds;

        public OnlineRoom(NetworkService net, RoomCode code, bool host, bool quick)
        {
            _net = net;
            Code = code;
            IsHost = host;
            IsQuick = quick;
            _random = new System.Random(Environment.TickCount ^ (int)net.LocalClientId);
            _config = new RoomConfig { Mode = quick ? RoomMode.SingleRace : RoomMode.Cup, Difficulty = 1, QuickRace = quick };
            if (quick)
            {
                _config.Track = (byte)_random.Next(Math.Max(1, Tracks().Count));
            }

            RegisterHandlers();
            _net.ClientConnected += HandleClientConnected;
            _net.ClientDisconnected += HandleClientDisconnected;
            _net.ConnectionLost += HandleConnectionLost;

            LobbySlot me = OwnHello();
            if (IsHost)
            {
                me.State = SlotState.Human;
                me.ClientId = net.LocalClientId;
                me.Ready = true;
                me.Pet = FirstFreePet(me.Pet, -1);
                _slots[0] = me;
                Publish();
            }
            else
            {
                SendHello(me);
            }
        }

        // -----------------------------------------------------------------
        // State
        // -----------------------------------------------------------------

        public RoomCode Code { get; }

        public bool IsHost { get; }

        public bool IsQuick { get; }

        public RoomPhase Phase { get; private set; } = RoomPhase.Lobby;

        public RoomConfig Config => _config;

        public bool IsConnected => _net != null && _net.IsConnected;

        /// <summary>Slot of a client id, or -1.</summary>
        public int SlotOf(ulong clientId)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_slots[i].State == SlotState.Human && _slots[i].ClientId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        public int LocalSlot => SlotOf(_net.LocalClientId);

        public LobbySlot Slot(int index) => _slots[index];

        public Emote EmoteOf(int slot) => Time.unscaledTime - _emoteTimes[slot] < 3f ? _emotes[slot] : Emote.None;

        public bool AcceptsPlayers => Phase == RoomPhase.Lobby;

        public int Humans
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Slots; i++)
                {
                    count += _slots[i].State == SlotState.Human ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Every child in the room has ticked Ready (the host counts as ready).</summary>
        public bool EveryoneReady
        {
            get
            {
                for (int i = 0; i < Slots; i++)
                {
                    if (_slots[i].State == SlotState.Human && !_slots[i].Ready)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Seconds until a Quick Race starts by itself.</summary>
        public float QuickStartIn => _quickTimer;

        /// <summary>Raised when anything in the lobby changed (re-draw).</summary>
        public event Action Changed;

        /// <summary>A race is about to load (all phones).</summary>
        public event Action RaceStarting;

        /// <summary>The current in-race handler, when a race scene is loaded.</summary>
        public OnlineRace Race { get; internal set; }

        public static PetCatalog Pets() => ProfileService.Ensure().Pets;

        public static SessionCatalog Catalog() => ServiceLocator.TryGet(out SessionCatalog catalog) ? catalog : null;

        /// <summary>The tracks a room can race (all but Endless), in catalog order on every phone.</summary>
        public static List<TrackDefinition> Tracks()
        {
            var list = new List<TrackDefinition>();
            SessionCatalog catalog = Catalog();
            if (catalog != null && catalog.Tracks != null)
            {
                foreach (TrackDefinition track in catalog.Tracks.Tracks)
                {
                    if (track != null && !track.IsEndless)
                    {
                        list.Add(track);
                    }
                }
            }

            return list;
        }

        // -----------------------------------------------------------------
        // Local choices (any phone)
        // -----------------------------------------------------------------

        /// <summary>Next / previous pet that nobody else in the room has.</summary>
        public void CyclePet(int direction)
        {
            int slot = LocalSlot;
            PetCatalog pets = Pets();
            if (slot < 0 || pets == null || pets.Pets.Count == 0 || Phase != RoomPhase.Lobby)
            {
                return;
            }

            int count = pets.Pets.Count;
            int pet = _slots[slot].Pet;
            for (int i = 0; i < count; i++)
            {
                pet = (pet + direction + count) % count;
                if (!PetTaken(pet, slot))
                {
                    break;
                }
            }

            RequestPet((byte)pet);
        }

        public void SetReady(bool ready)
        {
            int slot = LocalSlot;
            if (slot < 0)
            {
                return;
            }

            if (IsHost)
            {
                _slots[slot].Ready = ready;
                Publish();
                return;
            }

            using (var w = new FastBufferWriter(8, Allocator.Temp))
            {
                w.WriteValueSafe(ready);
                _net.SendToHost(NetMsg.Ready, w, NetworkDelivery.ReliableSequenced);
            }
        }

        /// <summary>A preset emote (wave, heart, thumbs-up, laugh), at most one every 2 seconds.</summary>
        public bool SendEmote(Emote emote)
        {
            int slot = LocalSlot;
            if (slot < 0 || emote == Emote.None || Time.unscaledTime - _lastEmoteSent < EmoteCooldown)
            {
                return false;
            }

            _lastEmoteSent = Time.unscaledTime;
            if (IsHost)
            {
                ShowEmote(slot, emote);
                BroadcastEmote(slot, emote);
            }
            else
            {
                using (var w = new FastBufferWriter(8, Allocator.Temp))
                {
                    w.WriteValueSafe((byte)emote);
                    _net.SendToHost(NetMsg.Emote, w, NetworkDelivery.ReliableSequenced);
                }
            }

            return true;
        }

        // -----------------------------------------------------------------
        // Host choices
        // -----------------------------------------------------------------

        public void SetMode(RoomMode mode)
        {
            if (!IsHost || IsQuick)
            {
                return;
            }

            _config.Mode = mode;
            Publish();
        }

        /// <summary>Next / previous cup (cup mode) or track (single race).</summary>
        public void CycleChoice(int direction)
        {
            if (!IsHost || IsQuick)
            {
                return;
            }

            if (_config.Mode == RoomMode.Cup)
            {
                int cups = Catalog() != null ? Catalog().Cups.Count : 1;
                _config.Cup = (byte)((_config.Cup + direction + cups) % Math.Max(1, cups));
            }
            else
            {
                int tracks = Math.Max(1, Tracks().Count);
                _config.Track = (byte)((_config.Track + direction + tracks) % tracks);
            }

            Publish();
        }

        public void SetDifficulty(int level)
        {
            if (!IsHost)
            {
                return;
            }

            _config.Difficulty = (byte)Mathf.Clamp(level, 0, 2);
            Publish();
        }

        public bool CanStart => IsHost && Phase == RoomPhase.Lobby && EveryoneReady;

        /// <summary>Host: fills empty places with computer pets and starts the race on every phone.</summary>
        public void StartRace()
        {
            if (!CanStart)
            {
                return;
            }

            FillBots();
            Phase = RoomPhase.Racing;
            int seed = _random.Next(1, int.MaxValue);
            double startAt = _net.ServerTime + StartLeadSeconds;
            using (var w = new FastBufferWriter(512, Allocator.Temp))
            {
                WriteStart(w, seed, startAt);
                _net.SendToClients(NetMsg.Start, w, NetworkDelivery.ReliableSequenced);
            }

            Publish();
            BeginRace(seed, startAt);
        }

        public void HostNextRound()
        {
            if (!IsHost)
            {
                return;
            }

            double startAt = _net.ServerTime + StartLeadSeconds + 2f;
            using (var w = new FastBufferWriter(16, Allocator.Temp))
            {
                w.WriteValueSafe(startAt);
                _net.SendToClients(NetMsg.NextRound, w, NetworkDelivery.ReliableSequenced);
            }

            NextRound(startAt);
        }

        public void HostBackToRoom()
        {
            if (!IsHost)
            {
                return;
            }

            using (var w = new FastBufferWriter(8, Allocator.Temp))
            {
                w.WriteValueSafe((byte)0);
                _net.SendToClients(NetMsg.BackToRoom, w, NetworkDelivery.ReliableSequenced);
            }

            BackToRoom();
        }

        public void LeaveRoom()
        {
            _net.Leave();
            if (ServiceLocator.TryGet(out SessionService sessions) && sessions.Current != null)
            {
                sessions.EndSession();
            }
        }

        // -----------------------------------------------------------------
        // Messages
        // -----------------------------------------------------------------

        private void RegisterHandlers()
        {
            if (IsHost)
            {
                _net.Register(NetMsg.Hello, OnHello);
                _net.Register(NetMsg.PickPet, OnPickPet);
                _net.Register(NetMsg.Ready, OnReady);
                _net.Register(NetMsg.Emote, OnEmoteRequest);
                _net.Register(NetMsg.State, (sender, r) => Race?.OnClientState(sender, r));
                _net.Register(NetMsg.Finish, (sender, r) => Race?.OnClientFinish(sender, r));
                _net.Register(NetMsg.Pickup, (sender, r) => Race?.OnClientPickup(sender, r));
            }
            else
            {
                _net.Register(NetMsg.Lobby, OnLobby);
                _net.Register(NetMsg.Emote, OnEmoteBroadcast);
                _net.Register(NetMsg.Start, OnStart);
                _net.Register(NetMsg.NextRound, OnNextRound);
                _net.Register(NetMsg.BackToRoom, (sender, r) => BackToRoom());
                _net.Register(NetMsg.States, (sender, r) => Race?.OnStates(r));
                _net.Register(NetMsg.Outcome, (sender, r) => Race?.OnOutcome(r));
            }
        }

        /// <summary>Unhooks everything (leaving the room).</summary>
        internal void Close()
        {
            foreach (string name in new[]
                     {
                         NetMsg.Hello, NetMsg.PickPet, NetMsg.Ready, NetMsg.Emote, NetMsg.State, NetMsg.Finish, NetMsg.Pickup,
                         NetMsg.Lobby, NetMsg.Start, NetMsg.NextRound, NetMsg.BackToRoom, NetMsg.States, NetMsg.Outcome
                     })
            {
                _net.Unregister(name);
            }

            _net.ClientConnected -= HandleClientConnected;
            _net.ClientDisconnected -= HandleClientDisconnected;
            _net.ConnectionLost -= HandleConnectionLost;
            if (ServiceLocator.TryGet(out IOnlineFlow flow) && ReferenceEquals(flow, this))
            {
                ServiceLocator.Unregister<IOnlineFlow>();
            }
        }

        private void Publish()
        {
            if (IsHost)
            {
                using (var w = new FastBufferWriter(256, Allocator.Temp))
                {
                    w.WriteValueSafe((byte)Phase);
                    _config.Write(w);
                    for (int i = 0; i < Slots; i++)
                    {
                        _slots[i].Write(w);
                    }

                    _net.SendToClients(NetMsg.Lobby, w, NetworkDelivery.ReliableSequenced);
                }
            }

            Changed?.Invoke();
        }

        private void OnLobby(ulong sender, FastBufferReader r)
        {
            r.ReadValueSafe(out byte phase);
            Phase = (RoomPhase)phase;
            _config.Read(r);
            for (int i = 0; i < Slots; i++)
            {
                _slots[i].Read(r);
            }

            Changed?.Invoke();
        }

        // ----- Host side -----

        private void HandleClientConnected(ulong clientId)
        {
            // The new phone introduces itself with Hello; nothing to do until then.
        }

        private void OnHello(ulong sender, FastBufferReader r)
        {
            var slot = new LobbySlot();
            slot.Read(r);
            int free = SlotOf(sender) >= 0 ? SlotOf(sender) : FirstEmptySlot();
            if (free < 0 || Phase != RoomPhase.Lobby)
            {
                return;
            }

            slot.State = SlotState.Human;
            slot.ClientId = sender;
            slot.Ready = IsQuick;
            slot.Pet = FirstFreePet(slot.Pet, free);
            _slots[free] = slot;
            GameLog.Info("Online: " + NetWords.Nickname(slot.NickAdjective, slot.NickAnimal, slot.NickNumber) + " joined (slot " + free + ").");
            Publish();
        }

        private void OnPickPet(ulong sender, FastBufferReader r)
        {
            r.ReadValueSafe(out byte pet);
            int slot = SlotOf(sender);
            if (slot >= 0 && Phase == RoomPhase.Lobby && !PetTaken(pet, slot))
            {
                _slots[slot].Pet = pet;
                _slots[slot].Ready = IsQuick;
                Publish();
            }
        }

        private void OnReady(ulong sender, FastBufferReader r)
        {
            r.ReadValueSafe(out bool ready);
            int slot = SlotOf(sender);
            if (slot >= 0)
            {
                _slots[slot].Ready = ready;
                Publish();
            }
        }

        private void OnEmoteRequest(ulong sender, FastBufferReader r)
        {
            r.ReadValueSafe(out byte emote);
            int slot = SlotOf(sender);
            if (slot < 0 || emote == 0 || emote > (byte)Emote.Laugh || Time.unscaledTime - _emoteTimes[slot] < EmoteCooldown)
            {
                return;
            }

            ShowEmote(slot, (Emote)emote);
            BroadcastEmote(slot, (Emote)emote);
        }

        private void BroadcastEmote(int slot, Emote emote)
        {
            using (var w = new FastBufferWriter(8, Allocator.Temp))
            {
                w.WriteValueSafe((byte)slot);
                w.WriteValueSafe((byte)emote);
                _net.SendToClients(NetMsg.Emote, w, NetworkDelivery.ReliableSequenced);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            int slot = SlotOf(clientId);
            if (slot < 0)
            {
                return;
            }

            if (Phase == RoomPhase.Racing)
            {
                // A computer pet takes over from where the child's pet was.
                _slots[slot].State = SlotState.Bot;
                _slots[slot].ClientId = 0;
                Race?.TakeOver(slot);
                GameLog.Info("Online: slot " + slot + " left mid-race; a computer pet takes over.");
            }
            else
            {
                _slots[slot] = default;
            }

            Publish();
        }

        /// <summary>Called by the service every frame while connected: Quick Race starts by itself.</summary>
        internal void Tick()
        {
            if (!IsHost || !IsQuick || Phase != RoomPhase.Lobby)
            {
                return;
            }

            _quickTimer -= Time.unscaledDeltaTime;
            if (_quickTimer <= 0f || Humans >= Slots)
            {
                _quickTimer = QuickStartSeconds;
                for (int i = 0; i < Slots; i++)
                {
                    _slots[i].Ready = _slots[i].State == SlotState.Human || _slots[i].Ready;
                }

                StartRace();
            }
        }

        private void FillBots()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_slots[i].State == SlotState.Empty || _slots[i].State == SlotState.Bot)
                {
                    _slots[i] = new LobbySlot
                    {
                        State = SlotState.Bot,
                        Pet = FirstFreePet(NetMsg.None, i),
                        Outfit0 = NetMsg.None, Outfit1 = NetMsg.None, Outfit2 = NetMsg.None,
                        Outfit3 = NetMsg.None, Outfit4 = NetMsg.None, Outfit5 = NetMsg.None
                    };
                }
            }
        }

        private void WriteStart(FastBufferWriter w, int seed, double startAt)
        {
            _config.Write(w);
            w.WriteValueSafe(seed);
            w.WriteValueSafe(startAt);
            for (int i = 0; i < Slots; i++)
            {
                _slots[i].Write(w);
            }
        }

        // ----- Client side -----

        private void SendHello(LobbySlot me)
        {
            using (var w = new FastBufferWriter(64, Allocator.Temp))
            {
                me.Write(w);
                _net.SendToHost(NetMsg.Hello, w, NetworkDelivery.ReliableSequenced);
            }
        }

        private void RequestPet(byte pet)
        {
            if (IsHost)
            {
                int slot = LocalSlot;
                if (slot >= 0 && !PetTaken(pet, slot))
                {
                    _slots[slot].Pet = pet;
                    Publish();
                }

                return;
            }

            using (var w = new FastBufferWriter(8, Allocator.Temp))
            {
                w.WriteValueSafe(pet);
                _net.SendToHost(NetMsg.PickPet, w, NetworkDelivery.ReliableSequenced);
            }
        }

        private void OnEmoteBroadcast(ulong sender, FastBufferReader r)
        {
            r.ReadValueSafe(out byte slot);
            r.ReadValueSafe(out byte emote);
            if (slot < Slots)
            {
                ShowEmote(slot, (Emote)emote);
            }
        }

        private void OnStart(ulong sender, FastBufferReader r)
        {
            _config.Read(r);
            r.ReadValueSafe(out int seed);
            r.ReadValueSafe(out double startAt);
            for (int i = 0; i < Slots; i++)
            {
                _slots[i].Read(r);
            }

            Phase = RoomPhase.Racing;
            Changed?.Invoke();
            BeginRace(seed, startAt);
        }

        private void OnNextRound(ulong sender, FastBufferReader r)
        {
            r.ReadValueSafe(out double startAt);
            NextRound(startAt);
        }

        private void HandleConnectionLost()
        {
            Race?.HostLeft();
        }

        // -----------------------------------------------------------------
        // Races (every phone)
        // -----------------------------------------------------------------

        /// <summary>Builds this phone's view of the race from the room and loads the race scene.</summary>
        private void BeginRace(int seed, double startAt)
        {
            if (!ServiceLocator.TryGet(out SessionService sessions))
            {
                sessions = SessionService.Ensure(Catalog());
            }

            OnlineLineup lineup = BuildLineup(seed, startAt);
            SessionCatalog catalog = Catalog();
            string myPet = lineup.Slots[lineup.LocalSlot].PetId;
            var difficulty = (AiSkillTier)_config.Difficulty;
            RaceSession session;
            if (_config.Mode == RoomMode.Cup && catalog != null && catalog.Cups.Count > 0)
            {
                session = RaceSession.ForCup(catalog.Cups[Mathf.Clamp(_config.Cup, 0, catalog.Cups.Count - 1)], myPet, difficulty);
            }
            else
            {
                List<TrackDefinition> tracks = Tracks();
                session = RaceSession.ForSingleRace(tracks[Mathf.Clamp(_config.Track, 0, tracks.Count - 1)], myPet, difficulty);
            }

            session.Online = lineup;
            RaceStarting?.Invoke();
            sessions.StartOnline(session);
        }

        private OnlineLineup BuildLineup(int seed, double startAt)
        {
            var lineup = new OnlineLineup { IsHost = IsHost, Seed = seed, StartAtServerTime = startAt };
            PetCatalog pets = Pets();
            CosmeticCatalog cosmetics = CosmeticsService.Ensure().Catalog;
            ulong me = _net.LocalClientId;
            for (int i = 0; i < Slots; i++)
            {
                LobbySlot slot = _slots[i];
                bool human = slot.State == SlotState.Human;
                var outfit = new string[NetMsg.OutfitSlots];
                for (int o = 0; o < outfit.Length; o++)
                {
                    byte item = slot.GetOutfit(o);
                    outfit[o] = cosmetics != null && item < cosmetics.Items.Count ? cosmetics.Items[item].ItemId : null;
                }

                lineup.Slots[i] = new OnlineSlot
                {
                    PetId = pets != null && slot.Pet < pets.Pets.Count ? pets.Pets[slot.Pet].PetId : string.Empty,
                    IsHuman = human,
                    IsLocal = human && slot.ClientId == me,
                    SimulatedHere = !human && IsHost,
                    Nickname = human ? NetWords.Nickname(slot.NickAdjective, slot.NickAnimal, slot.NickNumber) : null,
                    Outfit = outfit
                };

                if (lineup.Slots[i].IsLocal)
                {
                    lineup.LocalSlot = i;
                }
            }

            lineup.Count = Slots;
            return lineup;
        }

        private void NextRound(double startAt)
        {
            if (!ServiceLocator.TryGet(out SessionService sessions) || sessions.Current == null || sessions.Current.Online == null)
            {
                return;
            }

            OnlineLineup lineup = sessions.Current.Online;
            lineup.StartAtServerTime = startAt;
            for (int i = 0; i < lineup.Count; i++)
            {
                // A child who left is a computer pet from now on (simulated by the host).
                if (lineup.Slots[i].IsHuman && _slots[i].State == SlotState.Bot)
                {
                    lineup.Slots[i].IsHuman = false;
                    lineup.Slots[i].SimulatedHere = IsHost;
                }
            }

            sessions.Continue();
        }

        private void BackToRoom()
        {
            Phase = RoomPhase.Lobby;
            for (int i = 0; i < Slots; i++)
            {
                if (_slots[i].State == SlotState.Bot)
                {
                    _slots[i] = default;
                }
                else if (_slots[i].State == SlotState.Human && _slots[i].ClientId != _net.LocalClientId)
                {
                    _slots[i].Ready = IsQuick;
                }
            }

            if (IsHost)
            {
                Publish();
            }

            if (ServiceLocator.TryGet(out SessionService sessions) && sessions.Current != null)
            {
                sessions.EndSession();
            }
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private void ShowEmote(int slot, Emote emote)
        {
            _emotes[slot] = emote;
            _emoteTimes[slot] = Time.unscaledTime;
            Changed?.Invoke();
        }

        private int FirstEmptySlot()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (_slots[i].State == SlotState.Empty)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool PetTaken(int pet, int exceptSlot)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (i != exceptSlot && _slots[i].State != SlotState.Empty && _slots[i].Pet == pet)
                {
                    return true;
                }
            }

            return false;
        }

        private byte FirstFreePet(byte wanted, int forSlot)
        {
            int count = Pets() != null ? Pets().Pets.Count : 0;
            if (wanted < count && !PetTaken(wanted, forSlot))
            {
                return wanted;
            }

            for (int pet = 0; pet < count; pet++)
            {
                if (!PetTaken(pet, forSlot))
                {
                    return (byte)pet;
                }
            }

            return 0;
        }

        /// <summary>This phone's introduction: a fresh generated nickname, the chosen pet and its outfit.</summary>
        private LobbySlot OwnHello()
        {
            var me = new LobbySlot
            {
                NickAdjective = (byte)_random.Next(NetWords.NicknameAdjectives),
                NickAnimal = (byte)_random.Next(NetWords.NicknameAnimals),
                NickNumber = (byte)_random.Next(1, 100),
                Pet = 0
            };

            ProfileService profile = ProfileService.Ensure();
            PetCatalog pets = profile.Pets;
            PetDefinition chosen = profile.SelectedPet;
            if (pets != null && chosen != null)
            {
                for (int i = 0; i < pets.Pets.Count; i++)
                {
                    if (pets.Pets[i] == chosen)
                    {
                        me.Pet = (byte)i;
                    }
                }
            }

            CosmeticsService wardrobe = CosmeticsService.Ensure();
            for (int s = 0; s < NetMsg.OutfitSlots; s++)
            {
                CosmeticItemDefinition item = chosen != null ? wardrobe.Equipped(chosen.PetId, (CosmeticSlot)s) : null;
                int index = -1;
                if (item != null && wardrobe.Catalog != null)
                {
                    for (int i = 0; i < wardrobe.Catalog.Items.Count; i++)
                    {
                        if (wardrobe.Catalog.Items[i] == item)
                        {
                            index = i;
                        }
                    }
                }

                me.SetOutfit(s, index >= 0 && index < NetMsg.None ? (byte)index : NetMsg.None);
            }

            return me;
        }
    }
}
