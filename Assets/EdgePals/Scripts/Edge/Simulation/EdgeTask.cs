namespace EdgePals.Edge.Simulation
{
    /// <summary>The kinds of work a multiplayer race would offload (SIMULATED).</summary>
    public enum EdgeTaskType
    {
        PositionUpdate = 0,
        ActionEvent = 1,
        CollisionValidation = 2,
        CheckpointSync = 3,
        PowerUpEvent = 4,
        RaceStateUpdate = 5,
        FinishSync = 6
    }

    /// <summary>Where a task can be processed (SIMULATED nodes - nothing is sent anywhere).</summary>
    public enum EdgeNodeKind
    {
        Local = 0,
        Edge1 = 1,
        Edge2 = 2,
        Cloud = 3
    }

    /// <summary>
    /// One simulated task, made from one real game event. Plain data: it can be generated,
    /// queued, logged and replayed without touching the scene.
    /// </summary>
    public struct EdgeTask
    {
        public int Id;
        public EdgeTaskType Type;
        public int RacerId;

        /// <summary>Race time the task was created, milliseconds.</summary>
        public double CreatedMs;

        public int PayloadBytes;

        /// <summary>Processing cost at the reference speed (1.0), milliseconds.</summary>
        public float ComputeMs;

        /// <summary>Response time the task must meet, milliseconds.</summary>
        public float DeadlineMs;
    }

    /// <summary>What a node looks like to a strategy at the moment of a decision (SIMULATED).</summary>
    public struct NodeObservation
    {
        public bool Available;

        /// <summary>Current round-trip network latency, ms (0 for Local).</summary>
        public float LatencyMs;

        /// <summary>Current bandwidth, Mbps (Local: the device's internal rate).</summary>
        public float BandwidthMbps;

        /// <summary>Background load (0..1) plus queued backlog per slot in 100 ms units.</summary>
        public float Load;

        /// <summary>Estimated response time for the task being decided, ms.</summary>
        public float EstimatedResponseMs;

        public float BaseLatencyMs;
    }

    /// <summary>The simulated result of running one task on one node.</summary>
    public struct EdgeOutcome
    {
        public EdgeNodeKind Node;
        public bool NodeAvailable;
        public float LatencyMs;
        public float BandwidthMbps;
        public float Load;
        public float UploadMs;
        public float QueueWaitMs;
        public float ProcessingMs;
        public float ResponseMs;
        public bool DeadlineMet;

        /// <summary>Local only: rough battery cost estimate, millijoules.</summary>
        public float BatteryMilliJoules;
    }
}
