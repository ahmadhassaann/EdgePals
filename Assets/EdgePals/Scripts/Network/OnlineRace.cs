using System.Collections.Generic;
using EdgePals.AI;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Player;
using EdgePals.PowerUps;
using EdgePals.Race;
using EdgePals.Scoring;
using EdgePals.Session;
using EdgePals.Utilities;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace EdgePals.Network
{
    /// <summary>
    /// One online race on this phone (P11). Added to the race scene when it loads for a room.
    ///
    /// Movement is client-owned: each phone simulates only its own pet (the host also runs the
    /// computer pets) and sends a small <see cref="RacerNetState"/> ~12 times a second on the
    /// unreliable-sequenced channel. The host relays everyone's states to everyone. Other pets
    /// are puppets, drawn from a short snapshot buffer 100 ms behind the newest data (with a
    /// capped extrapolation when packets are late), so local controls never wait for the
    /// network and remote pets move smoothly.
    ///
    /// Light host authority: phones report their own finish (reliable), the host checks it is
    /// plausible, decides when the race is over, ranks everyone and sends the one official
    /// result, so every phone shows the same standings and cup points. If a child's phone drops
    /// out, a computer pet takes over that pet; if the host leaves, the race ends kindly and
    /// keeps what was earned.
    /// </summary>
    public sealed class OnlineRace : MonoBehaviour, IOnlineRaceAuthority
    {
        private const float SendInterval = 1f / 12f;
        private const float InterpolationDelay = 0.1f;
        private const float MaxExtrapolation = 0.25f;
        private const int BufferSize = 16;
        private const float BotGraceSeconds = 6f;
        private const float HumanGraceSeconds = 30f;
        private const float RaceCapSeconds = 300f;
        private const float PlausibleTopSpeed = 30f;
        private const int Slots = OnlineLineup.MaxSlots;

        private struct Snapshot
        {
            public float Time;
            public float Distance;
            public byte Lane;
            public byte Flags;
            public float Speed;
        }

        private sealed class RemoteBuffer
        {
            public readonly Snapshot[] Items = new Snapshot[BufferSize];
            public int Count;
            public int Head;
            public float Lag;
            public bool HasLag;
            public byte LastFlags;

            public ref Snapshot Newest => ref Items[(Head + BufferSize - 1) % BufferSize];

            public Snapshot At(int ageIndex)
            {
                // 0 = oldest held.
                int start = (Head + BufferSize - Count) % BufferSize;
                return Items[(start + ageIndex) % BufferSize];
            }

            public void Add(in Snapshot s)
            {
                Items[Head] = s;
                Head = (Head + 1) % BufferSize;
                Count = Mathf.Min(Count + 1, BufferSize);
            }

            public void Clear()
            {
                Count = 0;
                Head = 0;
                HasLag = false;
                LastFlags = 0;
            }
        }

        private NetworkService _net;
        private OnlineRoom _room;
        private OnlineLineup _lineup;
        private RaceManager _manager;
        private ScoreSystem _scores;
        private RaceEvents _events;
        private readonly RemoteBuffer[] _buffers = new RemoteBuffer[Slots];
        private readonly RacerNetState[] _latest = new RacerNetState[Slots];
        private readonly bool[] _hasLatest = new bool[Slots];
        private readonly bool[] _simulatedHere = new bool[Slots];

        // Where each remote pet is drawn: follows the sampled network position, but a late
        // update after a hiccup is eased in over ~0.2 s instead of snapping.
        private readonly float[] _shown = new float[Slots];
        private readonly bool[] _hasShown = new bool[Slots];
        private const float CatchUpRate = 6f;
        private const float MaxCatchUpFraction = 0.35f;
        private const float MinCatchUpSpeed = 1.5f;
        private const float SnapDistance = 8f;

        // Host: reported results.
        private readonly NetPlacing[] _reports = new NetPlacing[Slots];
        private readonly bool[] _reported = new bool[Slots];
        private readonly List<OnlinePlacing> _official = new List<OnlinePlacing>(Slots);
        private readonly List<int> _rankOrder = new List<int>(Slots);
        private bool _hasOfficial;
        private bool _ended;
        private bool _released;
        private bool _sentOwnFinish;
        private float _sendTimer;
        private float _allHumansDoneAt = -1f;
        private float _firstHumanDoneAt = -1f;

        /// <summary>True when the race ended because the host left.</summary>
        public bool HostWentAway { get; private set; }

        /// <summary>Raised on this phone when the host left mid-race (show "Race ended - well done!").</summary>
        public static event System.Action HostLeftRace;

        /// <summary>Creates the handler for a freshly loaded online race scene.</summary>
        public static OnlineRace Attach(NetworkService net, OnlineRoom room, OnlineLineup lineup, RaceManager manager, UnityEngine.SceneManagement.Scene scene)
        {
            var go = new GameObject("[OnlineRace]");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            var race = go.AddComponent<OnlineRace>();
            race.Setup(net, room, lineup, manager);
            return race;
        }

        private void Setup(NetworkService net, OnlineRoom room, OnlineLineup lineup, RaceManager manager)
        {
            _net = net;
            _room = room;
            _lineup = lineup;
            _manager = manager;
            for (int i = 0; i < Slots; i++)
            {
                _buffers[i] = new RemoteBuffer();
                _simulatedHere[i] = i < lineup.Count && (lineup.Slots[i].IsLocal || lineup.Slots[i].SimulatedHere);
            }

            manager.HoldStart();
            manager.SetOnlineAuthority(this);
            room.Race = this;
        }

        private void Start()
        {
            ServiceLocator.TryGet(out _scores);
            ServiceLocator.TryGet(out _events);
            if (_events != null)
            {
                _events.Any += HandleRaceEvent;
            }
        }

        private void OnDestroy()
        {
            if (_events != null)
            {
                _events.Any -= HandleRaceEvent;
            }

            if (_room != null && ReferenceEquals(_room.Race, this))
            {
                _room.Race = null;
            }
        }

        // -----------------------------------------------------------------
        // Frame
        // -----------------------------------------------------------------

        private void Update()
        {
            if (_manager == null)
            {
                return;
            }

            // Every phone starts the countdown at the same server time.
            if (!_released && (_net == null || !_net.IsConnected || _net.ServerTime >= _lineup.StartAtServerTime))
            {
                _released = true;
                _manager.ReleaseStart();
            }

            RaceState state = _manager.State;
            if (state != RaceState.Racing)
            {
                return;
            }

            if (HostWentAway)
            {
                FinishAlone();
                return;
            }

            ApplyRemotePets();

            _sendTimer -= Time.deltaTime;
            if (_sendTimer <= 0f)
            {
                _sendTimer += SendInterval;
                if (_sendTimer < 0f)
                {
                    _sendTimer = SendInterval;
                }

                SendStates();
            }

            ReportOwnFinish();
            if (_lineup.IsHost)
            {
                HostCheckFinished();
            }
        }

        // -----------------------------------------------------------------
        // Sending
        // -----------------------------------------------------------------

        private RacerNetState Capture(int slot)
        {
            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            RaceParticipant participant = field[slot];
            RunnerController runner = participant.Runner;
            byte flags = 0;
            if (runner != null && runner.IsJumping)
            {
                flags |= RacerNetState.Airborne;
            }

            if (runner != null && runner.IsSliding)
            {
                flags |= RacerNetState.Sliding;
            }

            if (participant.IsStumbling)
            {
                flags |= RacerNetState.Stumbling;
            }

            if (participant.HasFinished)
            {
                flags |= RacerNetState.Finished;
            }

            var state = new RacerNetState
            {
                Slot = (byte)slot,
                RaceTime = _manager.ElapsedSeconds,
                Distance = participant.DistanceTravelled,
                Lane = (byte)(runner != null ? runner.CurrentLane : 0),
                Flags = flags,
                Speed = runner != null ? runner.ForwardSpeed : 0f,
                PowerUp = NetMsg.None,
                Combo = 1
            };

            PowerUpController powers = participant.GetComponent<PowerUpController>();
            if (powers != null && powers.State.Timed != null && powers.Catalog != null)
            {
                IReadOnlyList<PowerUpDefinition> list = powers.Catalog.PowerUps;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] == powers.State.Timed)
                    {
                        state.PowerUp = (byte)i;
                        state.PowerUpLeft = powers.State.TimedRemaining;
                    }
                }
            }

            ScoreTracker tracker = _scores != null ? _scores.For(slot) : null;
            if (tracker != null)
            {
                state.Combo = (byte)Mathf.Clamp(tracker.ComboMultiplier, 0, 255);
            }

            return state;
        }

        private void SendStates()
        {
            int count = Mathf.Min(_lineup.Count, _manager.Participants.Count);
            if (!_lineup.IsHost)
            {
                int me = _lineup.LocalSlot;
                if (me < count)
                {
                    using (var w = new FastBufferWriter(RacerNetState.Size + 8, Allocator.Temp))
                    {
                        Capture(me).Write(w);
                        _net.SendToHost(NetMsg.State, w, NetworkDelivery.UnreliableSequenced);
                    }
                }

                return;
            }

            // Host: everyone it simulates, plus the newest state each client sent.
            using (var w = new FastBufferWriter(1 + Slots * RacerNetState.Size + 8, Allocator.Temp))
            {
                byte n = 0;
                for (int i = 0; i < count; i++)
                {
                    n += (byte)(_simulatedHere[i] || _hasLatest[i] ? 1 : 0);
                }

                w.WriteValueSafe(n);
                for (int i = 0; i < count; i++)
                {
                    if (_simulatedHere[i])
                    {
                        Capture(i).Write(w);
                    }
                    else if (_hasLatest[i])
                    {
                        _latest[i].Write(w);
                    }
                }

                _net.SendToClients(NetMsg.States, w, NetworkDelivery.UnreliableSequenced);
            }
        }

        // -----------------------------------------------------------------
        // Receiving
        // -----------------------------------------------------------------

        /// <summary>Host: a client's own pet state.</summary>
        internal void OnClientState(ulong sender, FastBufferReader reader)
        {
            var state = new RacerNetState();
            state.Read(reader);
            int slot = _room.SlotOf(sender);
            if (slot < 0 || slot != state.Slot || slot >= Slots || _simulatedHere[slot])
            {
                return;
            }

            _latest[slot] = state;
            _hasLatest[slot] = true;
            Store(state);
        }

        /// <summary>Client: the host's relay of every pet.</summary>
        internal void OnStates(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte n);
            var state = new RacerNetState();
            for (int i = 0; i < n; i++)
            {
                state.Read(reader);
                if (state.Slot < Slots && !_simulatedHere[state.Slot])
                {
                    Store(state);
                }
            }
        }

        private void Store(in RacerNetState state)
        {
            RemoteBuffer buffer = _buffers[state.Slot];
            if (buffer.Count > 0 && state.RaceTime <= buffer.Newest.Time)
            {
                return;
            }

            buffer.Add(new Snapshot
            {
                Time = state.RaceTime,
                Distance = state.Distance,
                Lane = state.Lane,
                Flags = state.Flags,
                Speed = state.Speed
            });

            // How far behind our clock this pet's data arrives (smoothed): the render time sits
            // a fixed 100 ms behind that, so the buffer always has two snapshots to blend.
            float lag = Mathf.Clamp(_manager.ElapsedSeconds - state.RaceTime, 0f, 0.6f);
            buffer.Lag = buffer.HasLag ? Mathf.Lerp(buffer.Lag, lag, 0.1f) : lag;
            buffer.HasLag = true;
        }

        private void ApplyRemotePets()
        {
            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            int count = Mathf.Min(_lineup.Count, field.Count);
            for (int slot = 0; slot < count; slot++)
            {
                RemoteBuffer buffer = _buffers[slot];
                if (_simulatedHere[slot] || buffer.Count == 0)
                {
                    continue;
                }

                RunnerController runner = field[slot].Runner;
                if (runner == null || !runner.IsPuppet)
                {
                    continue;
                }

                float renderTime = _manager.ElapsedSeconds - buffer.Lag - InterpolationDelay;
                Sample(buffer, renderTime, out Snapshot s);
                float shown = SmoothShown(slot, s.Distance, s.Speed);
                runner.ApplyPuppetState(shown, s.Lane, (s.Flags & RacerNetState.Airborne) != 0,
                    (s.Flags & RacerNetState.Sliding) != 0, s.Speed);

                bool stumbling = (s.Flags & RacerNetState.Stumbling) != 0;
                if (stumbling && (buffer.LastFlags & RacerNetState.Stumbling) == 0)
                {
                    runner.PuppetStumble(ObstacleKind.SmallBarrier);
                }

                buffer.LastFlags = s.Flags;
            }
        }

        /// <summary>
        /// Keeps a remote pet's drawn distance moving at its speed and closes any gap to the
        /// network position smoothly (exponential catch-up); only a big jump (a takeover or a
        /// long freeze) is shown as is.
        /// </summary>
        private float SmoothShown(int slot, float target, float speed)
        {
            float dt = Time.deltaTime;
            if (!_hasShown[slot] || Mathf.Abs(target - _shown[slot]) > SnapDistance)
            {
                _hasShown[slot] = true;
                _shown[slot] = target;
                return target;
            }

            // Run on at the pet's own speed, then close the gap to the network position at a
            // limited extra pace (at most ~35% faster or slower than the pet itself): after a
            // stall the pet visibly hurries or eases off for a moment, it never jumps.
            float pace = Mathf.Max(0f, speed);
            float predicted = _shown[slot] + pace * dt;
            float error = target - predicted;
            float wanted = error * (1f - Mathf.Exp(-CatchUpRate * dt));
            float limit = (MinCatchUpSpeed + pace * MaxCatchUpFraction) * dt;
            _shown[slot] = Mathf.Max(_shown[slot], predicted + Mathf.Clamp(wanted, -limit, limit));
            return _shown[slot];
        }

        /// <summary>Snapshot interpolation, with a short capped extrapolation past the newest one.</summary>
        private static void Sample(RemoteBuffer buffer, float time, out Snapshot result)
        {
            Snapshot oldest = buffer.At(0);
            if (buffer.Count == 1 || time <= oldest.Time)
            {
                result = buffer.Count == 1 ? buffer.At(0) : oldest;
                if (buffer.Count == 1 && time > result.Time)
                {
                    result.Distance += result.Speed * Mathf.Min(time - result.Time, MaxExtrapolation);
                }

                return;
            }

            for (int i = 1; i < buffer.Count; i++)
            {
                Snapshot b = buffer.At(i);
                if (time <= b.Time)
                {
                    Snapshot a = buffer.At(i - 1);
                    float t = Mathf.InverseLerp(a.Time, b.Time, time);
                    result = t < 0.5f ? a : b;
                    result.Distance = Mathf.Lerp(a.Distance, b.Distance, t);
                    result.Speed = Mathf.Lerp(a.Speed, b.Speed, t);
                    return;
                }
            }

            result = buffer.At(buffer.Count - 1);
            result.Distance += result.Speed * Mathf.Min(time - result.Time, MaxExtrapolation);
        }

        // -----------------------------------------------------------------
        // Pickups (reliable, per player)
        // -----------------------------------------------------------------

        private void HandleRaceEvent(RaceEventData data)
        {
            if (data.RacerId != _lineup.LocalSlot || _lineup.IsHost ||
                data.Type != RaceEventType.CoinCollected && data.Type != RaceEventType.StarCollected &&
                data.Type != RaceEventType.PowerUpCollected)
            {
                return;
            }

            // Each child's coins, stars and power-ups are their own; the host hears about them
            // reliably so the shared event stream (and P14's tasks) see every pickup.
            using (var w = new FastBufferWriter(32, Allocator.Temp))
            {
                w.WriteValueSafe((byte)data.RacerId);
                w.WriteValueSafe((byte)data.Type);
                w.WriteValueSafe(data.ValueA);
                w.WriteValueSafe(data.RaceTime);
                w.WriteValueSafe(data.Distance);
                _net.SendToHost(NetMsg.Pickup, w, NetworkDelivery.ReliableSequenced);
            }
        }

        /// <summary>Host: a child's pickup, raised on this phone's event stream.</summary>
        internal void OnClientPickup(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte slot);
            reader.ReadValueSafe(out byte type);
            reader.ReadValueSafe(out int value);
            reader.ReadValueSafe(out float time);
            reader.ReadValueSafe(out float distance);
            if (slot != _room.SlotOf(sender) || _events == null)
            {
                return;
            }

            _events.Raise(new RaceEventData((RaceEventType)type, slot, time, distance, 0, 0f, value));
        }

        // -----------------------------------------------------------------
        // Finishing
        // -----------------------------------------------------------------

        private NetPlacing OwnPlacing(int slot)
        {
            RaceParticipant participant = _manager.Participants[slot];
            var placing = new NetPlacing
            {
                Slot = (byte)slot,
                Finished = participant.HasFinished,
                FinishTime = participant.FinishTime,
                Distance = participant.DistanceTravelled,
                ObstacleHits = (short)participant.ObstacleHits
            };

            if (_scores != null)
            {
                _scores.TryGetStats(slot, out placing.Stats);
            }

            return placing;
        }

        private void ReportOwnFinish()
        {
            int me = _lineup.LocalSlot;
            if (_sentOwnFinish || me >= _manager.Participants.Count || !_manager.Participants[me].HasFinished)
            {
                return;
            }

            _sentOwnFinish = true;
            NetPlacing placing = OwnPlacing(me);
            if (_lineup.IsHost)
            {
                Accept(placing);
                return;
            }

            using (var w = new FastBufferWriter(64, Allocator.Temp))
            {
                placing.Write(w);
                _net.SendToHost(NetMsg.Finish, w, NetworkDelivery.ReliableSequenced);
            }
        }

        /// <summary>Host: a child crossed the line on their phone.</summary>
        internal void OnClientFinish(ulong sender, FastBufferReader reader)
        {
            var placing = new NetPlacing();
            placing.Read(reader);
            int slot = _room.SlotOf(sender);
            if (slot < 0 || slot != placing.Slot || _ended)
            {
                return;
            }

            // Light validation: on the line, and not faster than any pet could run.
            float finish = _manager.FinishDistance;
            bool plausible = placing.Finished && placing.Distance >= finish - 2f &&
                             placing.FinishTime >= finish / PlausibleTopSpeed &&
                             placing.FinishTime <= _manager.ElapsedSeconds + 2f;
            if (!plausible)
            {
                GameLog.Warning("Online: slot " + slot + " reported an implausible finish; ranked on distance instead.");
                placing.Finished = false;
            }

            Accept(placing);
        }

        private void Accept(NetPlacing placing)
        {
            if (placing.Slot >= Slots)
            {
                return;
            }

            _reports[placing.Slot] = placing;
            _reported[placing.Slot] = true;
        }

        /// <summary>Host: is the race over for everyone?</summary>
        private void HostCheckFinished()
        {
            if (_ended)
            {
                return;
            }

            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            int count = Mathf.Min(_lineup.Count, field.Count);
            bool allHumans = true;
            bool anyHuman = false;
            bool everyone = true;
            for (int i = 0; i < count; i++)
            {
                // Children (this phone, or a phone still connected) are done when their own
                // phone says so; computer pets when they cross the line here.
                bool child = _lineup.Slots[i].IsLocal || !_simulatedHere[i];
                bool done = child ? _reported[i] : field[i].HasFinished;
                everyone &= done;
                if (child)
                {
                    anyHuman |= done;
                    allHumans &= done;
                }
            }

            float now = _manager.ElapsedSeconds;
            if (anyHuman && _firstHumanDoneAt < 0f)
            {
                _firstHumanDoneAt = now;
            }

            if (allHumans && _allHumansDoneAt < 0f)
            {
                _allHumansDoneAt = now;
            }

            bool over = everyone ||
                        _allHumansDoneAt >= 0f && now - _allHumansDoneAt > BotGraceSeconds ||
                        _firstHumanDoneAt >= 0f && now - _firstHumanDoneAt > HumanGraceSeconds ||
                        now > RaceCapSeconds;
            if (over)
            {
                HostEndRace();
            }
        }

        /// <summary>Host: ranks everyone, sends the one official result and ends the race here.</summary>
        private void HostEndRace()
        {
            _ended = true;
            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            int count = Mathf.Min(_lineup.Count, field.Count);
            var placings = new NetPlacing[count];
            for (int i = 0; i < count; i++)
            {
                if (_reported[i])
                {
                    placings[i] = _reports[i];
                }
                else if (_simulatedHere[i])
                {
                    placings[i] = OwnPlacing(i);
                }
                else
                {
                    // A child who has not finished: where their pet was last seen.
                    placings[i] = new NetPlacing
                    {
                        Slot = (byte)i,
                        Distance = _hasLatest[i] ? _latest[i].Distance : field[i].DistanceTravelled,
                        ObstacleHits = (short)field[i].ObstacleHits
                    };
                    if (_scores != null)
                    {
                        _scores.TryGetStats(i, out placings[i].Stats);
                    }
                }
            }

            Rank(placings, count, _rankOrder);
            using (var w = new FastBufferWriter(1 + count * 64, Allocator.Temp))
            {
                w.WriteValueSafe((byte)count);
                for (int i = 0; i < count; i++)
                {
                    placings[i].Write(w);
                }

                _net.SendToClients(NetMsg.Outcome, w, NetworkDelivery.ReliableSequenced);
            }

            SetOfficial(placings, count);
            _manager.EndRaceNow();
        }

        /// <summary>
        /// The official order: finishers by finish time, then everyone else by distance.
        /// Ties keep slot order so every phone agrees. Writes Position into each placing.
        /// </summary>
        public static void Rank(NetPlacing[] placings, int count, List<int> order)
        {
            order.Clear();
            for (int i = 0; i < count; i++)
            {
                order.Add(i);
            }

            order.Sort((a, b) =>
            {
                NetPlacing x = placings[a];
                NetPlacing y = placings[b];
                if (x.Finished != y.Finished)
                {
                    return x.Finished ? -1 : 1;
                }

                int c = x.Finished ? x.FinishTime.CompareTo(y.FinishTime) : y.Distance.CompareTo(x.Distance);
                return c != 0 ? c : a.CompareTo(b);
            });

            for (int p = 0; p < order.Count; p++)
            {
                placings[order[p]].Position = (byte)(p + 1);
            }
        }

        /// <summary>Client: the host's official result.</summary>
        internal void OnOutcome(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte count);
            var placings = new NetPlacing[count];
            for (int i = 0; i < count; i++)
            {
                placings[i].Read(reader);
            }

            // This phone's own coins and stars are its own (the host may have missed a few).
            int me = _lineup.LocalSlot;
            if (me < count && _scores != null && _scores.TryGetStats(me, out RacerStats mine))
            {
                placings[me].Stats = mine;
            }

            SetOfficial(placings, count);
            _ended = true;
            _manager.EndRaceNow();
        }

        private void SetOfficial(NetPlacing[] placings, int count)
        {
            _official.Clear();
            for (int i = 0; i < count; i++)
            {
                _official.Add(placings[i].ToPlacing());
            }

            _hasOfficial = true;
        }

        bool IOnlineRaceAuthority.TryGetPlacings(List<OnlinePlacing> placings)
        {
            if (!_hasOfficial)
            {
                return false;
            }

            placings.Clear();
            placings.AddRange(_official);
            return true;
        }

        // -----------------------------------------------------------------
        // Departures
        // -----------------------------------------------------------------

        /// <summary>Host: a child's phone left mid-race; a computer pet carries on from where it was.</summary>
        internal void TakeOver(int slot)
        {
            if (slot < 0 || slot >= _lineup.Count || slot >= _manager.Participants.Count)
            {
                return;
            }

            _simulatedHere[slot] = true;
            _lineup.Slots[slot].SimulatedHere = true;
            _buffers[slot].Clear();
            _hasShown[slot] = false;
            _hasLatest[slot] = false;
            RaceParticipant participant = _manager.Participants[slot];
            RunnerController runner = participant.Runner;
            if (runner != null)
            {
                runner.SetPuppet(false);
                runner.InputEnabled = !participant.IsFrozen && !participant.HasFinished;
            }

            AiRunnerInput ai = participant.GetComponent<AiRunnerInput>();
            if (ai != null)
            {
                ai.enabled = true;
            }
        }

        /// <summary>Client: the host has gone. The race ends here, kindly, with what was earned.</summary>
        internal void HostLeft()
        {
            if (_ended && _hasOfficial)
            {
                return;
            }

            HostWentAway = true;
            _ended = true;
            _manager.SetOnlineAuthority(this);
            if (_manager.State == RaceState.Racing || _manager.State == RaceState.RaceComplete)
            {
                FinishAlone();
            }

            // Before GO the race ends the moment it would have started (Update).
            HostLeftRace?.Invoke();
            GameLog.Info("Online: the host left - race ended, rewards kept.");
        }

        /// <summary>This phone's own view becomes the result: the race ends now and nobody loses what they collected.</summary>
        private void FinishAlone()
        {
            if (_hasOfficial)
            {
                return;
            }

            IReadOnlyList<RaceParticipant> field = _manager.Participants;
            int count = Mathf.Min(_lineup.Count, field.Count);
            var placings = new NetPlacing[count];
            for (int i = 0; i < count; i++)
            {
                placings[i] = OwnPlacing(i);
            }

            Rank(placings, count, _rankOrder);
            SetOfficial(placings, count);
            _manager.EndRaceNow();
        }
    }
}
