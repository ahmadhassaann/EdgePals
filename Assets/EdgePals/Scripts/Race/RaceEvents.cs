using System;

namespace EdgePals.Race
{
    /// <summary>
    /// The race's public event stream. One instance per race scene, registered in the
    /// ServiceLocator by <see cref="RaceEventRelay"/>.
    ///
    /// Consumers (HUD, scoring, audio, networking, the Edge Computing simulation) subscribe
    /// either to a single type or to <see cref="Any"/>. They never need to know which gameplay
    /// component produced a fact, and gameplay never needs to know who is listening.
    ///
    /// Resolve it with <c>ServiceLocator.TryGet(out RaceEvents events)</c>: it only exists
    /// while a race scene is loaded.
    /// </summary>
    public sealed class RaceEvents
    {
        public event Action<RaceEventData> RacerSpawned;
        public event Action<RaceEventData> LaneChanged;
        public event Action<RaceEventData> Jumped;
        public event Action<RaceEventData> Slid;
        public event Action<RaceEventData> ObstacleHit;

        /// <summary>A racer passed an obstacle row without stumbling on it.</summary>
        public event Action<RaceEventData> ObstacleCleared;

        public event Action<RaceEventData> CoinCollected;
        public event Action<RaceEventData> StarCollected;
        public event Action<RaceEventData> CheckpointReached;
        public event Action<RaceEventData> RacerFinished;
        public event Action<RaceEventData> RaceStateChanged;

        /// <summary>Each racer's position, throttled (about 10 Hz per racer).</summary>
        public event Action<RaceEventData> PositionSample;

        /// <summary>Every event of every type, after the typed event has been raised.</summary>
        public event Action<RaceEventData> Any;

        /// <summary>
        /// Publishes one event. Called by <see cref="RaceEventRelay"/>; a future network layer
        /// may also call it to republish remote racers' events.
        /// </summary>
        public void Raise(in RaceEventData data)
        {
            Action<RaceEventData> typed = GetTyped(data.Type);
            typed?.Invoke(data);
            Any?.Invoke(data);
        }

        /// <summary>Drops every listener. Called when the race scene unloads.</summary>
        public void Clear()
        {
            RacerSpawned = null;
            LaneChanged = null;
            Jumped = null;
            Slid = null;
            ObstacleHit = null;
            ObstacleCleared = null;
            CoinCollected = null;
            StarCollected = null;
            CheckpointReached = null;
            RacerFinished = null;
            RaceStateChanged = null;
            PositionSample = null;
            Any = null;
        }

        private Action<RaceEventData> GetTyped(RaceEventType type)
        {
            switch (type)
            {
                case RaceEventType.RacerSpawned: return RacerSpawned;
                case RaceEventType.LaneChanged: return LaneChanged;
                case RaceEventType.Jumped: return Jumped;
                case RaceEventType.Slid: return Slid;
                case RaceEventType.ObstacleHit: return ObstacleHit;
                case RaceEventType.ObstacleCleared: return ObstacleCleared;
                case RaceEventType.CoinCollected: return CoinCollected;
                case RaceEventType.StarCollected: return StarCollected;
                case RaceEventType.CheckpointReached: return CheckpointReached;
                case RaceEventType.RacerFinished: return RacerFinished;
                case RaceEventType.RaceStateChanged: return RaceStateChanged;
                case RaceEventType.PositionSample: return PositionSample;
                default: return null;
            }
        }
    }
}
