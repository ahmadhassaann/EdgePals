using System;
using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Race;
using EdgePals.Utilities;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace EdgePals.Network
{
    /// <summary>Where a room is in its life.</summary>
    public enum NetState
    {
        Offline = 0,
        Connecting = 1,
        InRoom = 2,
        Failed = 3
    }

    /// <summary>
    /// The online connection (P11). Created on first use - only when a child opens Multiplayer -
    /// so offline modes never start any networking. Owns a Netcode NetworkManager with Unity
    /// Transport on a persistent object, and connects one of two ways:
    ///   Relay: through Unity Gaming Services (anonymous sign-in, Relay, sessions), when the
    ///          project is linked to a Unity Cloud project - phones anywhere.
    ///   Local: direct to an address (this PC, or the same Wi-Fi) - development and tests,
    ///          and the fallback until the project is linked.
    /// Joining is checked by the host: same game version, room not full, and (local mode) the
    /// right room code. The room itself (lobby, races) is <see cref="OnlineRoom"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NetworkService : MonoBehaviour
    {
        public const ushort LocalPort = 7777;
        public const int MaxPlayers = 4;

        /// <summary>Messages and rules change between versions: rooms only mix equal versions.</summary>
        public const int ProtocolVersion = 1;

        private static NetworkService _instance;

        private NetworkManager _manager;
        private UnityTransport _transport;
        private readonly List<ulong> _remoteClients = new List<ulong>(4);
        private RoomCode _expectedCode;
        private float _rttTimer;
        private bool _shuttingDown;

        public NetState State { get; private set; } = NetState.Offline;

        /// <summary>Localization key of the last failure (shown to the child).</summary>
        public string LastErrorKey { get; private set; } = string.Empty;

        public bool UsesRelay { get; private set; }

        public NetworkManager Manager => _manager;

        public bool IsHost => _manager != null && _manager.IsHost;

        public bool IsConnected => _manager != null && (_manager.IsHost || _manager.IsConnectedClient);

        public ulong LocalClientId => _manager != null ? _manager.LocalClientId : 0;

        /// <summary>Clients other than the host (host only).</summary>
        public IReadOnlyList<ulong> RemoteClients => _remoteClients;

        public OnlineRoom Room { get; private set; }

        /// <summary>Address used by the local test mode ("-epHost 192.168.1.20" on the command line).</summary>
        public string LocalAddress { get; set; } = "127.0.0.1";

        public static string GameVersion => Application.version + "/" + ProtocolVersion;

        /// <summary>
        /// Always use the local test mode, even when the project is linked to Unity Cloud
        /// ("-epLocal" on the command line, and the automated tests).
        /// </summary>
        public bool ForceLocal { get; set; }

        /// <summary>True when rooms go through Relay (linked project, not forced local).</summary>
        public bool RelayAvailable => !ForceLocal && RelaySessions.IsConfigured;

        public event Action<NetState> StateChanged;

        /// <summary>Host: a client connected (approved).</summary>
        public event Action<ulong> ClientConnected;

        /// <summary>Host: a client left or dropped.</summary>
        public event Action<ulong> ClientDisconnected;

        /// <summary>This phone lost the room (the host left, or the connection broke).</summary>
        public event Action ConnectionLost;

        /// <summary>The service, created on first use (persists across scenes).</summary>
        public static NetworkService Ensure()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var go = new GameObject("[Network]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<NetworkService>();
            _instance.Build();
            ServiceLocator.Register(_instance);
            return _instance;
        }

        /// <summary>The service if it was ever started; null when the game has only been played offline.</summary>
        public static NetworkService Existing => _instance;

        private void Build()
        {
            _transport = gameObject.AddComponent<UnityTransport>();

            // A phone that vanishes (app killed, signal lost) is noticed within a few seconds,
            // so a computer pet takes over its pet quickly instead of after the 30 s default.
            _transport.DisconnectTimeoutMS = 5000;
            _transport.HeartbeatTimeoutMS = 500;
            _transport.ConnectTimeoutMS = 1000;
            _transport.MaxConnectAttempts = 10;
            _manager = gameObject.AddComponent<NetworkManager>();
            _manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = _transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                TickRate = 30,
                ClientConnectionBufferTimeout = 10
            };
            _manager.ConnectionApprovalCallback = Approve;
            _manager.OnClientConnectedCallback += HandleClientConnected;
            _manager.OnClientDisconnectCallback += HandleClientDisconnected;
            _manager.OnTransportFailure += HandleTransportFailure;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            ReadCommandLine();
        }

        /// <summary>A race scene loaded for a room: give it its online handler (before the race's Start).</summary>
        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (Room == null || !ServiceLocator.TryGet(out EdgePals.Session.SessionService sessions) ||
                sessions.Current == null || sessions.Current.Online == null || !ServiceLocator.TryGet(out RaceManager race))
            {
                return;
            }

            OnlineRace.Attach(this, Room, sessions.Current.Online, race, scene);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
                _instance = null;
                if (ServiceLocator.TryGet(out NetworkService registered) && ReferenceEquals(registered, this))
                {
                    ServiceLocator.Unregister<NetworkService>();
                }
            }
        }

        // -----------------------------------------------------------------
        // Starting and leaving
        // -----------------------------------------------------------------

        /// <summary>Hosts a room: friends join with <paramref name="code"/> (or Quick Race fills it).</summary>
        public async void Host(RoomCode code, bool quick)
        {
            if (!BeginConnecting())
            {
                return;
            }

            _expectedCode = code;
            SetPayload(code);
            bool ok;
            if (!ForceLocal && await RelaySessions.SignInAsync())
            {
                UsesRelay = true;
                ok = await RelaySessions.HostAsync(code, quick, GameVersion) && _manager.IsHost;
            }
            else
            {
                UsesRelay = false;
                _transport.SetConnectionData(LocalAddress, LocalPort, "0.0.0.0");
                ok = _manager.StartHost();
            }

            Finish(ok, "net.error.host", code, true, quick);
        }

        /// <summary>Joins a friend's room by its code.</summary>
        public async void Join(RoomCode code)
        {
            if (!BeginConnecting())
            {
                return;
            }

            _expectedCode = code;
            _pendingCode = code;
            _pendingQuick = false;
            SetPayload(code);
            bool ok;
            if (!ForceLocal && await RelaySessions.SignInAsync())
            {
                UsesRelay = true;
                ok = await RelaySessions.JoinAsync(code, GameVersion);
            }
            else
            {
                UsesRelay = false;
                _transport.SetConnectionData(LocalAddress, LocalPort);
                ok = _manager.StartClient();
            }

            if (!ok)
            {
                Finish(false, "net.error.join", code, false, false);
            }

            // Otherwise a client is "in" once the host approves it (OnClientConnected).
        }

        /// <summary>Quick Race: joins an open public room or makes one. Needs Unity Cloud; locally it hosts.</summary>
        public async void Quick()
        {
            if (!BeginConnecting())
            {
                return;
            }

            var random = new System.Random(Environment.TickCount);
            RoomCode code = RoomCode.Random(random);
            if (!ForceLocal && await RelaySessions.SignInAsync())
            {
                UsesRelay = true;
                SetPayload(code);
                _pendingCode = code;
                _pendingQuick = true;
                bool ok = await RelaySessions.QuickAsync(code, GameVersion);
                if (ok && RelaySessions.TryGetCode(out RoomCode joined))
                {
                    code = joined;
                }

                if (ok && _manager.IsHost)
                {
                    Finish(true, "net.error.quick", code, true, true);
                }
                else if (ok)
                {
                    _pendingCode = code;
                    _pendingQuick = true;
                }
                else
                {
                    Finish(false, "net.error.quick", code, false, true);
                }

                return;
            }

            // Not linked to Unity Cloud: a local quick room on this PC (development).
            UsesRelay = false;
            _expectedCode = code;
            SetPayload(code);
            _transport.SetConnectionData(LocalAddress, LocalPort, "0.0.0.0");
            Finish(_manager.StartHost(), "net.error.quick", code, true, true);
        }

        private RoomCode _pendingCode;
        private bool _pendingQuick;

        public async void Leave()
        {
            if (_shuttingDown)
            {
                return;
            }

            _shuttingDown = true;
            Room?.Close();
            Room = null;
            if (_manager != null && (_manager.IsListening || _manager.ShutdownInProgress))
            {
                _manager.Shutdown();
            }

            await RelaySessions.LeaveAsync();
            _remoteClients.Clear();
            _shuttingDown = false;
            SetState(NetState.Offline);
        }

        private bool BeginConnecting()
        {
            if (State == NetState.Connecting || IsConnected)
            {
                return false;
            }

            LastErrorKey = string.Empty;
            SetState(NetState.Connecting);
            return true;
        }

        private void Finish(bool ok, string errorKey, RoomCode code, bool host, bool quick)
        {
            if (!ok)
            {
                LastErrorKey = errorKey;
                if (_manager.IsListening)
                {
                    _manager.Shutdown();
                }

                SetState(NetState.Failed);
                return;
            }

            if (host)
            {
                OpenRoom(code, true, quick);
            }
        }

        private void OpenRoom(RoomCode code, bool host, bool quick)
        {
            Room = new OnlineRoom(this, code, host, quick);
            ServiceLocator.Register<EdgePals.Session.IOnlineFlow>(Room);
            GameLog.Info("Online room " + code + (host ? " hosted" : " joined") + (UsesRelay ? " via Relay." : " (local test mode)."));
            SetState(NetState.InRoom);
        }

        private void SetState(NetState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }

        // -----------------------------------------------------------------
        // Connections
        // -----------------------------------------------------------------

        private void SetPayload(RoomCode code)
        {
            var payload = new byte[7];
            payload[0] = code.Word1;
            payload[1] = code.Word2;
            payload[2] = code.Number;
            BitConverter.GetBytes(ProtocolVersion).CopyTo(payload, 3);
            _manager.NetworkConfig.ConnectionData = payload;
        }

        /// <summary>Host: who may come in. Same version, a free place, and (local mode) the right code.</summary>
        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == _manager.LocalClientId)
            {
                response.Approved = true;
                return;
            }

            byte[] data = request.Payload;
            bool versionOk = data != null && data.Length >= 7 && BitConverter.ToInt32(data, 3) == ProtocolVersion;
            bool codeOk = UsesRelay || data != null && data.Length >= 3 &&
                          new RoomCode(data[0], data[1], data[2]).Equals(_expectedCode);
            bool roomOk = _remoteClients.Count < MaxPlayers - 1 && (Room == null || Room.AcceptsPlayers);
            response.Approved = versionOk && codeOk && roomOk;
            response.Reason = !versionOk ? "version" : !codeOk ? "code" : !roomOk ? "full" : string.Empty;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_manager.IsHost)
            {
                if (clientId != _manager.LocalClientId && !_remoteClients.Contains(clientId))
                {
                    _remoteClients.Add(clientId);
                    ClientConnected?.Invoke(clientId);
                }

                return;
            }

            if (clientId == _manager.LocalClientId && Room == null)
            {
                OpenRoom(_pendingCode, false, _pendingQuick);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_manager.IsHost)
            {
                if (_remoteClients.Remove(clientId))
                {
                    ClientDisconnected?.Invoke(clientId);
                }

                return;
            }

            // A client hears this for itself when the host goes away or refuses it.
            if (clientId == _manager.LocalClientId || clientId == NetworkManager.ServerClientId)
            {
                LoseConnection();
            }
        }

        private void HandleTransportFailure()
        {
            LoseConnection();
        }

        private void LoseConnection()
        {
            if (_shuttingDown)
            {
                return;
            }

            bool wasInRoom = Room != null;
            if (!wasInRoom)
            {
                LastErrorKey = "net.error.join";
            }

            ConnectionLost?.Invoke();
            Leave();
            if (!wasInRoom)
            {
                SetState(NetState.Failed);
            }
        }

        // -----------------------------------------------------------------
        // Messages
        // -----------------------------------------------------------------

        public void Register(string name, CustomMessagingManager.HandleNamedMessageDelegate handler)
        {
            _manager.CustomMessagingManager.RegisterNamedMessageHandler(name, handler);
        }

        public void Unregister(string name)
        {
            if (_manager != null && _manager.CustomMessagingManager != null)
            {
                _manager.CustomMessagingManager.UnregisterNamedMessageHandler(name);
            }
        }

        /// <summary>Client to host.</summary>
        public void SendToHost(string name, FastBufferWriter writer, NetworkDelivery delivery)
        {
            if (IsConnected && !_manager.IsHost)
            {
                if (_testDelay > 0f || _testDrop > 0)
                {
                    Hold(name, writer, delivery, true);
                    return;
                }

                RawSend(name, NetworkManager.ServerClientId, writer, delivery);
            }
        }

        /// <summary>Host to every other phone.</summary>
        public void SendToClients(string name, FastBufferWriter writer, NetworkDelivery delivery)
        {
            if (_manager.IsHost && _remoteClients.Count > 0)
            {
                if (_testDelay > 0f || _testDrop > 0)
                {
                    Hold(name, writer, delivery, false);
                    return;
                }

                RawSend(name, _remoteClients, writer, delivery);
            }
        }

        private void RawSend(string name, ulong client, FastBufferWriter writer, NetworkDelivery delivery)
        {
            _manager.CustomMessagingManager.SendNamedMessage(name, client, writer, delivery);
        }

        private void RawSend(string name, IReadOnlyList<ulong> clients, FastBufferWriter writer, NetworkDelivery delivery)
        {
            _manager.CustomMessagingManager.SendNamedMessage(name, clients, writer, delivery);
        }

        /// <summary>Server time in seconds, the same on every phone (for the shared countdown).</summary>
        public double ServerTime => _manager != null && IsConnected ? _manager.ServerTime.Time : Time.realtimeSinceStartupAsDouble;

        // -----------------------------------------------------------------
        // REAL network measurements and the test simulator
        // -----------------------------------------------------------------

        private void Update()
        {
            if (!IsConnected)
            {
                _held.Clear();
                return;
            }

            FlushHeld();
            Room?.Tick();
            _rttTimer -= Time.unscaledDeltaTime;
            if (_rttTimer > 0f)
            {
                return;
            }

            _rttTimer = 5f;
            ReportRtt();
        }

        /// <summary>
        /// Logs the measured round-trip time to the host (clients) or each client (host), labelled
        /// REAL, and raises it on the race event stream so P14 can sit real numbers beside its
        /// simulated ones.
        /// </summary>
        private void ReportRtt()
        {
            ServiceLocator.TryGet(out RaceEvents events);
            if (_manager.IsHost)
            {
                for (int i = 0; i < _remoteClients.Count; i++)
                {
                    ulong rtt = _transport.GetCurrentRtt(_remoteClients[i]);
                    int slot = Room != null ? Room.SlotOf(_remoteClients[i]) : -1;
                    GameLog.Info("REAL RTT host->client " + _remoteClients[i] + " (slot " + slot + "): " + rtt + " ms");
                    events?.Raise(new RaceEventData(RaceEventType.NetworkRtt, slot, 0f, 0f, 0, 0f, (int)rtt, 1));
                }

                return;
            }

            ulong own = _transport.GetCurrentRtt(NetworkManager.ServerClientId);
            int mySlot = Room != null ? Room.LocalSlot : -1;
            GameLog.Info("REAL RTT client->host (slot " + mySlot + "): " + own + " ms");
            events?.Raise(new RaceEventData(RaceEventType.NetworkRtt, mySlot, 0f, 0f, 0, 0f, (int)own, 0));
        }

        // -----------------------------------------------------------------
        // TEST CONDITIONS (simulated, never in a release build)
        //
        // Unity Transport 2.7 no longer has a working built-in simulator, so test latency and
        // loss are applied here, to EdgePals' own messages: each send waits delayMs before it
        // leaves this phone (so one hop = delayMs, a relayed pet = 2 x delayMs), and
        // dropPercent of unreliable messages (pet states) are thrown away. Reliable messages
        // are never lost - like the real reliable channel, a "lost" one just arrives a round
        // trip later. REAL RTT logs measure the transport and do not include this delay.
        // -----------------------------------------------------------------

        private struct HeldMessage
        {
            public float Due;
            public string Name;
            public byte[] Bytes;
            public int Length;
            public NetworkDelivery Delivery;
            public bool ToHost;
        }

        private readonly List<HeldMessage> _held = new List<HeldMessage>(64);
        private readonly Stack<byte[]> _heldBuffers = new Stack<byte[]>(64);
        private readonly System.Random _testRandom = new System.Random(1234);
        private float _testDelay;
        private int _testDrop;

        /// <summary>Simulated test latency (ms, each way) and loss (% of unreliable messages). Editor and development builds only.</summary>
        public void SetTestConditions(int delayMs, int dropPercent)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _testDelay = Mathf.Max(0, delayMs) / 1000f;
            _testDrop = Mathf.Clamp(dropPercent, 0, 100);
            GameLog.Info("Network TEST CONDITIONS (simulated): " + delayMs + " ms each way, " + dropPercent + "% loss of unreliable messages.");
#endif
        }

        private void Hold(string name, FastBufferWriter writer, NetworkDelivery delivery, bool toHost)
        {
            bool unreliable = delivery == NetworkDelivery.Unreliable || delivery == NetworkDelivery.UnreliableSequenced;
            float delay = _testDelay;
            if (_testRandom.Next(100) < _testDrop)
            {
                if (unreliable)
                {
                    return;
                }

                delay += _testDelay * 2f + 0.05f;
            }

            // Sequenced and reliable-sequenced messages keep their order (no overtaking).
            float due = Time.unscaledTime + delay;
            if (_held.Count > 0 && _held[_held.Count - 1].Due > due)
            {
                due = _held[_held.Count - 1].Due;
            }

            // Pooled copies, so the test conditions themselves add no garbage.
            int length = writer.Length;
            byte[] bytes = _heldBuffers.Count > 0 ? _heldBuffers.Pop() : null;
            if (bytes == null || bytes.Length < length)
            {
                bytes = new byte[Mathf.Max(512, length)];
            }

            using (var reader = new FastBufferReader(writer, Unity.Collections.Allocator.None))
            {
                reader.ReadBytesSafe(ref bytes, length);
            }

            _held.Add(new HeldMessage { Due = due, Name = name, Bytes = bytes, Length = length, Delivery = delivery, ToHost = toHost });
        }

        private void FlushHeld()
        {
            int sent = 0;
            float now = Time.unscaledTime;
            while (sent < _held.Count && _held[sent].Due <= now)
            {
                HeldMessage message = _held[sent];
                using (var w = new FastBufferWriter(message.Length + 8, Unity.Collections.Allocator.Temp))
                {
                    w.WriteBytesSafe(message.Bytes, message.Length);
                    if (message.ToHost && !_manager.IsHost)
                    {
                        RawSend(message.Name, NetworkManager.ServerClientId, w, message.Delivery);
                    }
                    else if (!message.ToHost && _manager.IsHost && _remoteClients.Count > 0)
                    {
                        RawSend(message.Name, _remoteClients, w, message.Delivery);
                    }
                }

                _heldBuffers.Push(message.Bytes);
                sent++;
            }

            if (sent > 0)
            {
                _held.RemoveRange(0, sent);
            }
        }

        private void ReadCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-epHost")
                {
                    LocalAddress = args[i + 1];
                }
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-epLocal")
                {
                    ForceLocal = true;
                }
            }
        }
    }
}
