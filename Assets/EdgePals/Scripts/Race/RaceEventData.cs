namespace EdgePals.Race
{
    /// <summary>What a <see cref="RaceEventData"/> describes.</summary>
    public enum RaceEventType
    {
        RacerSpawned = 0,
        LaneChanged = 1,
        Jumped = 2,
        Slid = 3,
        ObstacleHit = 4,
        ObstacleCleared = 5,
        CoinCollected = 6,
        StarCollected = 7,
        CheckpointReached = 8,
        RacerFinished = 9,
        RaceStateChanged = 10,
        PositionSample = 11,

        // P05 power-ups. ValueA is the power-up's (or signature's) index in the PowerUpCatalog.
        PowerUpCollected = 12,
        PowerUpStarted = 13,
        PowerUpEnded = 14,
        ShieldConsumed = 15,
        SignatureReady = 16,
        SignatureUsed = 17,

        // P06 worlds.
        WorldChanged = 18,

        // P08 scoring and Endless.
        ScoreChanged = 19,
        ComboChanged = 20,
        HeartsChanged = 21,

        // P11 online. REAL measurements, never simulated: ValueA = round-trip time in ms.
        NetworkRtt = 22,

        // P12 progression pickups (the local player only). ValueA = paw index / letter index.
        GoldenPawCollected = 23,
        LetterCollected = 24
    }

    /// <summary>Bit flags carried by <see cref="RaceEventType.PositionSample"/> in <see cref="RaceEventData.ValueB"/>.</summary>
    public static class RacerStateFlags
    {
        public const int Jumping = 1;
        public const int Sliding = 2;
        public const int Stumbling = 4;
        public const int Finished = 8;
    }

    /// <summary>
    /// One gameplay fact, as plain data.
    ///
    /// Deliberately a flat struct with no object references: the HUD, the network layer and
    /// the Edge Computing simulation all consume the same stream, and a struct can be copied,
    /// queued, serialised or replayed without touching the scene - and raised without
    /// allocating.
    ///
    /// The three generic values mean different things per type:
    ///
    /// | Type              | ValueA                      | ValueB                  | ValueF        |
    /// |-------------------|-----------------------------|-------------------------|---------------|
    /// | RacerSpawned      | 1 if player-controlled      | -                       | -             |
    /// | LaneChanged       | new lane                    | previous lane           | -             |
    /// | Jumped / Slid     | -                           | -                       | -             |
    /// | ObstacleHit       | (int)ObstacleKind           | -                       | -             |
    /// | ObstacleCleared   | (int)EvasionAction in lane  | row index               | row distance  |
    /// | CoinCollected     | coins gained                | -                       | -             |
    /// | StarCollected     | stars gained                | -                       | -             |
    /// | CheckpointReached | checkpoint index            | -                       | -             |
    /// | RacerFinished     | place (1 = first)           | -                       | finish time s |
    /// | RaceStateChanged  | (int)RaceState now          | (int)RaceState before   | -             |
    /// | PositionSample    | current place               | RacerStateFlags         | progress 0-1  |
    /// | PowerUpCollected  | power-up catalog index      | -                       | -             |
    /// | PowerUpStarted    | power-up catalog index      | -                       | duration s    |
    /// | PowerUpEnded      | power-up catalog index      | -                       | -             |
    /// | ShieldConsumed    | -                           | -                       | -             |
    /// | SignatureReady    | signature catalog index     | -                       | -             |
    /// | SignatureUsed     | signature catalog index     | -                       | -             |
    /// | WorldChanged      | new leg index (track legs)  | StableHash(worldId)     | gateway mid m |
    /// | ScoreChanged      | score (throttled ~10 Hz)    | combo multiplier        | -             |
    /// | ComboChanged      | combo multiplier (1-5)      | combo steps             | -             |
    /// | HeartsChanged     | hearts left (Endless)       | hearts at start         | -             |
    /// | NetworkRtt        | REAL measured RTT, ms       | 1 = host, 0 = client    | -             |
    /// | GoldenPawCollected| paw index on the track      | -                       | -             |
    /// | LetterCollected   | letter (0 P, 1 A, 2 W, 3 S) | -                       | -             |
    ///
    /// RacerId is -1 for race-wide events (RaceStateChanged).
    /// </summary>
    public readonly struct RaceEventData
    {
        public readonly RaceEventType Type;
        public readonly int RacerId;

        /// <summary>Seconds since GO. Zero before the race starts.</summary>
        public readonly float RaceTime;

        /// <summary>The racer's distance from the start line in metres, at the moment of the event.</summary>
        public readonly float Distance;

        public readonly int Lane;

        /// <summary>The racer's forward speed in metres/second.</summary>
        public readonly float Speed;

        public readonly int ValueA;
        public readonly int ValueB;
        public readonly float ValueF;

        public RaceEventData(
            RaceEventType type, int racerId, float raceTime, float distance, int lane, float speed,
            int valueA = 0, int valueB = 0, float valueF = 0f)
        {
            Type = type;
            RacerId = racerId;
            RaceTime = raceTime;
            Distance = distance;
            Lane = lane;
            Speed = speed;
            ValueA = valueA;
            ValueB = valueB;
            ValueF = valueF;
        }

        /// <summary>Readable one-liner for logs. Allocates, so never call it on a hot path.</summary>
        public override string ToString()
        {
            return "[" + Type + "] racer " + RacerId + " t=" + RaceTime.ToString("0.00") + "s d=" +
                   Distance.ToString("0.0") + "m lane " + Lane + " v=" + Speed.ToString("0.0") +
                   " a=" + ValueA + " b=" + ValueB + " f=" + ValueF.ToString("0.###");
        }
    }
}
