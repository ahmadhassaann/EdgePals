using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EdgePals.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace EdgePals.Network
{
    /// <summary>
    /// Unity Gaming Services for online rooms (P11): anonymous sign-in (no account, no personal
    /// data), Relay-backed sessions so phones connect without servers or port forwarding, and
    /// the friendly room code stored as a searchable session property. Only used when the
    /// project is linked to a Unity Cloud project; otherwise rooms use the local test mode.
    ///
    /// Free tier limits (2026): Relay and Sessions are free up to a monthly allowance of
    /// concurrent users / bandwidth; rooms here are 4 players with ~1 KB/s each, far below it.
    /// </summary>
    public static class RelaySessions
    {
        private const string CodeKey = "code";
        private const string KindKey = "kind";
        private const string VersionKey = "ver";
        private const string QuickKind = "quick";
        private const string FriendsKind = "friends";

        private static ISession _session;

        /// <summary>True when the build is linked to a Unity Cloud project (Relay can work).</summary>
        public static bool IsConfigured => !string.IsNullOrEmpty(Application.cloudProjectId);

        public static ISession Current => _session;

        /// <summary>Initialises Unity Services and signs in anonymously. False when offline or not configured.</summary>
        public static async Task<bool> SignInAsync()
        {
            if (!IsConfigured)
            {
                return false;
            }

            // P17: the children's release never starts Unity Gaming Services (no data leaves the phone).
            if (!EdgePals.Core.ReleaseFeatures.OnlinePlay)
            {
                GameLog.Info("Online play is not part of this build.");
                return false;
            }

            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                return true;
            }
            catch (Exception exception)
            {
                GameLog.Warning("Online sign-in failed: " + exception.Message);
                return false;
            }
        }

        private static SessionOptions Options(RoomCode code, bool quick, string version)
        {
            return new SessionOptions
            {
                MaxPlayers = 4,
                IsPrivate = false,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { CodeKey, new SessionProperty(code.ToString(), VisibilityPropertyOptions.Public, PropertyIndex.String1) },
                    { KindKey, new SessionProperty(quick ? QuickKind : FriendsKind, VisibilityPropertyOptions.Public, PropertyIndex.String2) },
                    { VersionKey, new SessionProperty(version, VisibilityPropertyOptions.Public, PropertyIndex.String3) }
                }
            }.WithRelayNetwork();
        }

        /// <summary>Hosts a room under <paramref name="code"/>. Starts Netcode as host through Relay.</summary>
        public static async Task<bool> HostAsync(RoomCode code, bool quick, string version)
        {
            try
            {
                _session = await MultiplayerService.Instance.CreateSessionAsync(Options(code, quick, version));
                return _session != null;
            }
            catch (Exception exception)
            {
                GameLog.Warning("Could not create an online room: " + exception.Message);
                return false;
            }
        }

        /// <summary>Joins the friends' room with this code (same game version). Starts Netcode as client.</summary>
        public static async Task<bool> JoinAsync(RoomCode code, string version)
        {
            try
            {
                var query = new QuerySessionsOptions
                {
                    FilterOptions = new List<FilterOption>
                    {
                        new FilterOption(FilterField.StringIndex1, code.ToString(), FilterOperation.Equal),
                        new FilterOption(FilterField.StringIndex3, version, FilterOperation.Equal)
                    }
                };
                QuerySessionsResults found = await MultiplayerService.Instance.QuerySessionsAsync(query);
                if (found == null || found.Sessions == null || found.Sessions.Count == 0)
                {
                    return false;
                }

                _session = await MultiplayerService.Instance.JoinSessionByIdAsync(found.Sessions[0].Id);
                return _session != null;
            }
            catch (Exception exception)
            {
                GameLog.Warning("Could not join that room: " + exception.Message);
                return false;
            }
        }

        /// <summary>Quick Race: joins any open public quick room of this version, or creates one.</summary>
        public static async Task<bool> QuickAsync(RoomCode newCode, string version)
        {
            try
            {
                var quick = new QuickJoinOptions
                {
                    Filters = new List<FilterOption>
                    {
                        new FilterOption(FilterField.StringIndex2, QuickKind, FilterOperation.Equal),
                        new FilterOption(FilterField.StringIndex3, version, FilterOperation.Equal),
                        new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater)
                    },
                    Timeout = TimeSpan.FromSeconds(3),
                    CreateSession = true
                };
                _session = await MultiplayerService.Instance.MatchmakeSessionAsync(quick, Options(newCode, true, version));
                return _session != null;
            }
            catch (Exception exception)
            {
                GameLog.Warning("Quick Race could not find or make a room: " + exception.Message);
                return false;
            }
        }

        /// <summary>The code of the room joined by Quick Race (read from its properties).</summary>
        public static bool TryGetCode(out RoomCode code)
        {
            code = default;
            return _session != null && _session.Properties != null && _session.Properties.TryGetValue(CodeKey, out SessionProperty value) &&
                   NetWords.TryParse(value.Value, out code);
        }

        public static async Task LeaveAsync()
        {
            ISession session = _session;
            _session = null;
            if (session == null)
            {
                return;
            }

            try
            {
                await session.LeaveAsync();
            }
            catch (Exception exception)
            {
                GameLog.Warning("Leaving the online room: " + exception.Message);
            }
        }
    }
}
