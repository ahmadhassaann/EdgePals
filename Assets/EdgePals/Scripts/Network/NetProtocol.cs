using EdgePals.Race;
using Unity.Netcode;

namespace EdgePals.Network
{
    /// <summary>
    /// Every message EdgePals sends (P11), as Netcode named messages. Small fixed-layout structs
    /// written into native buffers (no managed allocation). Pets, cups, tracks and wardrobe
    /// items travel as indexes into the catalogs every build shares (rooms are filtered by
    /// game version, so the indexes always agree).
    /// </summary>
    public static class NetMsg
    {
        public const string Hello = "ep.hello";
        public const string PickPet = "ep.pickpet";
        public const string Ready = "ep.ready";
        public const string Emote = "ep.emote";
        public const string Lobby = "ep.lobby";
        public const string HostConfig = "ep.config";
        public const string Start = "ep.start";
        public const string State = "ep.state";
        public const string States = "ep.states";
        public const string Finish = "ep.finish";
        public const string Outcome = "ep.outcome";
        public const string NextRound = "ep.next";
        public const string BackToRoom = "ep.room";
        public const string Pickup = "ep.pickup";

        /// <summary>No pet / no item.</summary>
        public const byte None = 255;

        public const int OutfitSlots = 6;
    }

    /// <summary>How a room races.</summary>
    public enum RoomMode : byte
    {
        Cup = 0,
        SingleRace = 1
    }

    /// <summary>One lobby place.</summary>
    public enum SlotState : byte
    {
        Empty = 0,
        Human = 1,
        Bot = 2
    }

    /// <summary>The preset emotes - the only way to "talk" (P11): no chat, no text.</summary>
    public enum Emote : byte
    {
        None = 0,
        Wave = 1,
        Heart = 2,
        ThumbsUp = 3,
        Laugh = 4
    }

    /// <summary>One lobby place as the host publishes it.</summary>
    public struct LobbySlot
    {
        public SlotState State;
        public ulong ClientId;
        public byte NickAdjective;
        public byte NickAnimal;
        public byte NickNumber;
        public byte Pet;
        public bool Ready;
        public byte Outfit0, Outfit1, Outfit2, Outfit3, Outfit4, Outfit5;

        public byte GetOutfit(int i)
        {
            switch (i)
            {
                case 0: return Outfit0;
                case 1: return Outfit1;
                case 2: return Outfit2;
                case 3: return Outfit3;
                case 4: return Outfit4;
                default: return Outfit5;
            }
        }

        public void SetOutfit(int i, byte value)
        {
            switch (i)
            {
                case 0: Outfit0 = value; break;
                case 1: Outfit1 = value; break;
                case 2: Outfit2 = value; break;
                case 3: Outfit3 = value; break;
                case 4: Outfit4 = value; break;
                default: Outfit5 = value; break;
            }
        }

        public void Write(FastBufferWriter w)
        {
            w.WriteValueSafe((byte)State);
            w.WriteValueSafe(ClientId);
            w.WriteValueSafe(NickAdjective);
            w.WriteValueSafe(NickAnimal);
            w.WriteValueSafe(NickNumber);
            w.WriteValueSafe(Pet);
            w.WriteValueSafe(Ready);
            for (int i = 0; i < NetMsg.OutfitSlots; i++)
            {
                w.WriteValueSafe(GetOutfit(i));
            }
        }

        public void Read(FastBufferReader r)
        {
            r.ReadValueSafe(out byte state);
            State = (SlotState)state;
            r.ReadValueSafe(out ClientId);
            r.ReadValueSafe(out NickAdjective);
            r.ReadValueSafe(out NickAnimal);
            r.ReadValueSafe(out NickNumber);
            r.ReadValueSafe(out Pet);
            r.ReadValueSafe(out Ready);
            for (int i = 0; i < NetMsg.OutfitSlots; i++)
            {
                r.ReadValueSafe(out byte item);
                SetOutfit(i, item);
            }
        }
    }

    /// <summary>The host's race choices.</summary>
    public struct RoomConfig
    {
        public RoomMode Mode;
        public byte Cup;
        public byte Track;
        public byte Difficulty;
        public bool QuickRace;

        public void Write(FastBufferWriter w)
        {
            w.WriteValueSafe((byte)Mode);
            w.WriteValueSafe(Cup);
            w.WriteValueSafe(Track);
            w.WriteValueSafe(Difficulty);
            w.WriteValueSafe(QuickRace);
        }

        public void Read(FastBufferReader r)
        {
            r.ReadValueSafe(out byte mode);
            Mode = (RoomMode)mode;
            r.ReadValueSafe(out Cup);
            r.ReadValueSafe(out Track);
            r.ReadValueSafe(out Difficulty);
            r.ReadValueSafe(out QuickRace);
        }
    }

    /// <summary>
    /// One racer's state, ~12 times a second (unreliable, sequenced): enough to show the pet
    /// moving, jumping, sliding and stumbling, plus its power-up and combo (also tasks for P14).
    /// </summary>
    public struct RacerNetState
    {
        public const byte Airborne = 1;
        public const byte Sliding = 2;
        public const byte Stumbling = 4;
        public const byte Finished = 8;

        public byte Slot;
        public float RaceTime;
        public float Distance;
        public byte Lane;
        public byte Flags;
        public float Speed;
        public byte PowerUp;
        public float PowerUpLeft;
        public byte Combo;

        public const int Size = 1 + 4 + 4 + 1 + 1 + 4 + 1 + 4 + 1;

        public void Write(FastBufferWriter w)
        {
            w.WriteValueSafe(Slot);
            w.WriteValueSafe(RaceTime);
            w.WriteValueSafe(Distance);
            w.WriteValueSafe(Lane);
            w.WriteValueSafe(Flags);
            w.WriteValueSafe(Speed);
            w.WriteValueSafe(PowerUp);
            w.WriteValueSafe(PowerUpLeft);
            w.WriteValueSafe(Combo);
        }

        public void Read(FastBufferReader r)
        {
            r.ReadValueSafe(out Slot);
            r.ReadValueSafe(out RaceTime);
            r.ReadValueSafe(out Distance);
            r.ReadValueSafe(out Lane);
            r.ReadValueSafe(out Flags);
            r.ReadValueSafe(out Speed);
            r.ReadValueSafe(out PowerUp);
            r.ReadValueSafe(out PowerUpLeft);
            r.ReadValueSafe(out Combo);
        }
    }

    /// <summary>A racer's result: sent by each phone for its own pet, and by the host for everyone.</summary>
    public struct NetPlacing
    {
        public byte Slot;
        public byte Position;
        public bool Finished;
        public float FinishTime;
        public float Distance;
        public short ObstacleHits;
        public RacerStats Stats;

        public void Write(FastBufferWriter w)
        {
            w.WriteValueSafe(Slot);
            w.WriteValueSafe(Position);
            w.WriteValueSafe(Finished);
            w.WriteValueSafe(FinishTime);
            w.WriteValueSafe(Distance);
            w.WriteValueSafe(ObstacleHits);
            w.WriteValueSafe(Stats.Score);
            w.WriteValueSafe(Stats.Coins);
            w.WriteValueSafe(Stats.Stars);
            w.WriteValueSafe(Stats.CleanPasses);
            w.WriteValueSafe(Stats.PerfectActions);
            w.WriteValueSafe(Stats.NearMisses);
            w.WriteValueSafe(Stats.BestCombo);
            w.WriteValueSafe(Stats.PowerUpsUsed);
        }

        public void Read(FastBufferReader r)
        {
            r.ReadValueSafe(out Slot);
            r.ReadValueSafe(out Position);
            r.ReadValueSafe(out Finished);
            r.ReadValueSafe(out FinishTime);
            r.ReadValueSafe(out Distance);
            r.ReadValueSafe(out ObstacleHits);
            r.ReadValueSafe(out Stats.Score);
            r.ReadValueSafe(out Stats.Coins);
            r.ReadValueSafe(out Stats.Stars);
            r.ReadValueSafe(out Stats.CleanPasses);
            r.ReadValueSafe(out Stats.PerfectActions);
            r.ReadValueSafe(out Stats.NearMisses);
            r.ReadValueSafe(out Stats.BestCombo);
            r.ReadValueSafe(out Stats.PowerUpsUsed);
        }

        public OnlinePlacing ToPlacing()
        {
            return new OnlinePlacing
            {
                RacerId = Slot,
                Position = Position,
                Finished = Finished,
                FinishTime = FinishTime,
                Distance = Distance,
                ObstacleHits = ObstacleHits,
                Stats = Stats
            };
        }
    }
}
