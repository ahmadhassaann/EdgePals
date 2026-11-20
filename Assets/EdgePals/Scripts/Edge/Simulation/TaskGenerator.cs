using EdgePals.Race;

namespace EdgePals.Edge.Simulation
{
    /// <summary>
    /// Turns real game events into SIMULATED edge tasks (P14). Feed it every
    /// <see cref="RaceEventData"/> (live from <see cref="RaceEvents"/>, or from a recording);
    /// it maps the event to a task type, applies the per-type rate limits and writes the task
    /// into a preallocated ring buffer. No allocation after construction.
    ///
    /// Mapping: PositionSample -> PositionUpdate; Jumped / Slid / LaneChanged / SignatureUsed /
    /// coin, star, golden paw and letter pickups -> ActionEvent; ObstacleHit / ObstacleCleared
    /// -> CollisionValidation; CheckpointReached / WorldChanged -> CheckpointSync; power-up
    /// collected / started / ended / shield -> PowerUpEvent; RaceStateChanged / ScoreChanged /
    /// ComboChanged / HeartsChanged -> RaceStateUpdate; RacerFinished -> FinishSync.
    /// Everything else (RacerSpawned, SignatureReady, NetworkRtt) makes no task.
    /// </summary>
    public sealed class TaskGenerator
    {
        public const int MaxRacers = 8;
        private const int TypeCount = 7;

        private readonly EdgeTaskSettings _settings;
        private readonly EdgeTask[] _ring;
        private readonly double[] _lastMs = new double[MaxRacers * TypeCount];
        private int _head;
        private int _count;
        private int _nextId;

        public TaskGenerator(EdgeTaskSettings settings, int capacity = 1024)
        {
            _settings = settings;
            _ring = new EdgeTask[capacity];
            Reset();
        }

        /// <summary>Tasks waiting to be taken.</summary>
        public int Pending => _count;

        /// <summary>Tasks made so far.</summary>
        public int Created => _nextId;

        /// <summary>Tasks dropped because the ring was full (should stay 0).</summary>
        public int Dropped { get; private set; }

        public void Reset()
        {
            _head = 0;
            _count = 0;
            _nextId = 0;
            Dropped = 0;
            for (int i = 0; i < _lastMs.Length; i++)
            {
                _lastMs[i] = double.NegativeInfinity;
            }
        }

        public static bool TryMap(RaceEventType type, out EdgeTaskType task)
        {
            switch (type)
            {
                case RaceEventType.PositionSample:
                    task = EdgeTaskType.PositionUpdate;
                    return true;
                case RaceEventType.Jumped:
                case RaceEventType.Slid:
                case RaceEventType.LaneChanged:
                case RaceEventType.SignatureUsed:
                case RaceEventType.CoinCollected:
                case RaceEventType.StarCollected:
                case RaceEventType.GoldenPawCollected:
                case RaceEventType.LetterCollected:
                    task = EdgeTaskType.ActionEvent;
                    return true;
                case RaceEventType.ObstacleHit:
                case RaceEventType.ObstacleCleared:
                    task = EdgeTaskType.CollisionValidation;
                    return true;
                case RaceEventType.CheckpointReached:
                case RaceEventType.WorldChanged:
                    task = EdgeTaskType.CheckpointSync;
                    return true;
                case RaceEventType.PowerUpCollected:
                case RaceEventType.PowerUpStarted:
                case RaceEventType.PowerUpEnded:
                case RaceEventType.ShieldConsumed:
                    task = EdgeTaskType.PowerUpEvent;
                    return true;
                case RaceEventType.RaceStateChanged:
                case RaceEventType.ScoreChanged:
                case RaceEventType.ComboChanged:
                case RaceEventType.HeartsChanged:
                    task = EdgeTaskType.RaceStateUpdate;
                    return true;
                case RaceEventType.RacerFinished:
                    task = EdgeTaskType.FinishSync;
                    return true;
                default:
                    task = EdgeTaskType.PositionUpdate;
                    return false;
            }
        }

        /// <summary>Makes a task from one event (if it maps and the rate limit allows). True if a task was queued.</summary>
        public bool Feed(in RaceEventData e)
        {
            if (!TryMap(e.Type, out EdgeTaskType type))
            {
                return false;
            }

            EdgeTaskTypeSettings costs = _settings != null ? _settings.For(type) : EdgeTaskSettings.Defaults()[(int)type];
            double nowMs = e.RaceTime * 1000.0;
            float interval = type == EdgeTaskType.PositionUpdate && _settings != null
                ? 1000f / _settings.positionUpdateHz - 1f
                : costs.minIntervalMs;
            int racer = e.RacerId < 0 ? MaxRacers - 1 : e.RacerId % MaxRacers;
            int slot = racer * TypeCount + (int)type;
            if (interval > 0f && nowMs - _lastMs[slot] < interval)
            {
                return false;
            }

            _lastMs[slot] = nowMs;
            if (_count >= _ring.Length)
            {
                Dropped++;
                return false;
            }

            _ring[(_head + _count) % _ring.Length] = new EdgeTask
            {
                Id = _nextId++,
                Type = type,
                RacerId = e.RacerId,
                CreatedMs = nowMs,
                PayloadBytes = costs.payloadBytes,
                ComputeMs = costs.computeMs,
                DeadlineMs = costs.deadlineMs
            };
            _count++;
            return true;
        }

        /// <summary>Takes the oldest waiting task.</summary>
        public bool TryTake(out EdgeTask task)
        {
            if (_count == 0)
            {
                task = default;
                return false;
            }

            task = _ring[_head];
            _head = (_head + 1) % _ring.Length;
            _count--;
            return true;
        }
    }
}
