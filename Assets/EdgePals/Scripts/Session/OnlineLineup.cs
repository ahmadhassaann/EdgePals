namespace EdgePals.Session
{
    /// <summary>One place in an online race (P11). Slot index = racer id, identical on every phone.</summary>
    public struct OnlineSlot
    {
        /// <summary>Which pet races in this slot (each pet at most once per room).</summary>
        public string PetId;

        /// <summary>A child's pet (true) or a bot filling an empty place (false).</summary>
        public bool IsHuman;

        /// <summary>This phone's own pet: simulated here, controlled by the touch screen.</summary>
        public bool IsLocal;

        /// <summary>
        /// Simulated on this phone by the AI (bots on the host, and a disconnected player's pet
        /// after a bot takes over). False = a puppet shown from the network.
        /// </summary>
        public bool SimulatedHere;

        /// <summary>Generated nickname shown for humans ("Brave Bunny 12"); bots use their pet's name.</summary>
        public string Nickname;

        /// <summary>The player's wardrobe item ids per slot (CosmeticSlot order), so friends see the outfit.</summary>
        public string[] Outfit;
    }

    /// <summary>
    /// What an online race looks like from this phone (P11): the slots in racer-id order, which
    /// slot is ours, whether we host, and the shared track seed. Plain data, filled by the
    /// network layer and read by the race scene's pet bench; offline races have none.
    /// </summary>
    public sealed class OnlineLineup
    {
        public const int MaxSlots = 4;

        public readonly OnlineSlot[] Slots = new OnlineSlot[MaxSlots];

        public int Count;
        public int LocalSlot;
        public bool IsHost;
        public int Seed;

        /// <summary>Server time (seconds) at which every phone starts its countdown.</summary>
        public double StartAtServerTime;
    }

    /// <summary>The online room's choices after a race, used by the Results screen (P11).</summary>
    public interface IOnlineFlow
    {
        bool IsHost { get; }

        /// <summary>True while still connected to the room.</summary>
        bool IsConnected { get; }

        /// <summary>Host: everyone goes on to the next cup round.</summary>
        void HostNextRound();

        /// <summary>Host: everyone goes back to the room (lobby) to race again.</summary>
        void HostBackToRoom();

        /// <summary>Leave the room and go home.</summary>
        void LeaveRoom();
    }
}
