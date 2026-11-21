using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Gameplay
{
    /// <summary>
    /// Keeps a small window of the track alive around the racer.
    ///
    /// A 60-90 second race is 600-900 metres long. Instantiating all of it would blow the
    /// memory and draw-call budget of a 4 GB phone, so only a few segments exist at any
    /// moment: everything ahead is planned data, everything behind is back in the pool.
    ///
    /// Segments, obstacles and collectibles all come from the same <see cref="PrefabPool"/>.
    /// In steady state this class allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackStreamer : MonoBehaviour
    {
        /// <summary>A segment currently instantiated in the world, plus everything spawned onto it.</summary>
        private sealed class ActiveSegment
        {
            public GameObject Instance;
            public int PlanIndex;

            /// <summary>Obstacles and collectibles spawned onto this segment, released with it.</summary>
            public readonly List<GameObject> Spawned = new List<GameObject>(16);
        }

        [Header("Dependencies")]
        [Tooltip("Pool used for segments, obstacles and collectibles.")]
        [SerializeField]
        private PrefabPool pool;

        [Tooltip("Shared spin/bob driver for collectibles.")]
        [SerializeField]
        private CollectibleAnimationDriver collectibleAnimationDriver;

        [Header("Prewarm")]
        [Tooltip("Instances of each obstacle and collectible prefab created before the race " +
                 "starts, so the opening seconds have no Instantiate spike.")]
        [SerializeField]
        [Range(0, 16)]
        private int prewarmPerPrefab = 4;

        [Header("Decoration")]
        [Tooltip("Optional component implementing ISegmentDecorator (e.g. PropScatterer). Spawns " +
                 "visual-only props when a segment streams in; they are released with the segment.")]
        [SerializeField]
        private MonoBehaviour segmentDecorator;

        /// <summary>
        /// Hard ceiling on live segments, so a bug in the distance bounds can never quietly
        /// instantiate the whole 740m track on a 4 GB phone.
        /// </summary>
        private const int MaxActiveSegments = 12;

        private readonly List<ActiveSegment> _active = new List<ActiveSegment>(12);
        private readonly Stack<ActiveSegment> _segmentRecords = new Stack<ActiveSegment>(8);

        private TrackConfig _config;
        private TrackPlan _plan;
        private RaceDirector _director;
        private ISegmentDecorator _decorator;

        private int _nextSegmentToSpawn;
        private int _nextPowerUp;
        private int _nextSpecial;
        private bool _hasPrewarmed;

        public bool IsReady { get; private set; }

        /// <summary>Called by the race director once the plan exists. Spawns the opening window.</summary>
        public void Initialise(TrackConfig config, TrackPlan plan, RaceDirector director)
        {
            _config = config;
            _plan = plan;
            _director = director;
            _nextSegmentToSpawn = 0;
            _nextPowerUp = 0;
            _nextSpecial = 0;

            if (pool == null)
            {
                GameLog.Error("TrackStreamer has no PrefabPool assigned.", this);
                return;
            }

            // Once per pool, not once per race: a restart re-initialises the streamer, and
            // prewarming again would add a whole fresh set of instances every retry.
            if (!_hasPrewarmed)
            {
                _decorator = segmentDecorator as ISegmentDecorator;
                if (segmentDecorator != null && _decorator == null)
                {
                    GameLog.Warning("TrackStreamer's Segment Decorator does not implement ISegmentDecorator. Ignored.", this);
                }

                Prewarm();
                if (director != null && director.PowerUpBubblePrefab != null)
                {
                    pool.Prewarm(director.PowerUpBubblePrefab, 4);
                }

                if (director != null && director.GoldenPawPrefab != null)
                {
                    pool.Prewarm(director.GoldenPawPrefab, 2);
                }

                if (director != null && director.LetterPrefab != null)
                {
                    pool.Prewarm(director.LetterPrefab, 1);
                }

                _decorator?.Prewarm(pool, plan,
                    director != null && director.TrackDefinition != null ? director.TrackDefinition.RandomSeed : 0);
                _hasPrewarmed = true;
            }

            int initialSegments = Mathf.Min(config.SegmentsAheadOfRacer, plan.Segments.Count);
            for (int i = 0; i < initialSegments; i++)
            {
                SpawnNextSegment();
            }

            IsReady = true;
        }

        /// <summary>
        /// Advances the streaming window. Driven by the race director rather than Update, so
        /// streaming always happens after the racers have moved this frame.
        ///
        /// With four racers the window has to span the whole field, not one pet. It spawns
        /// ahead of <paramref name="frontDistance"/> (the leader) and recycles behind
        /// <paramref name="rearDistance"/> (the straggler). Getting that backwards would
        /// recycle the ground a trailing player is still standing on, or leave a leading AI
        /// running into empty space - so the bounds are distances, not a segment count.
        /// </summary>
        public void UpdateStreaming(float frontDistance, float rearDistance)
        {
            if (!IsReady || _plan == null)
            {
                return;
            }

            float segmentLength = GetAverageSegmentLength();

            // Recycle only what the LAST racer has genuinely left behind.
            float recycleBehind = _config.SegmentsBehindRacer * segmentLength;
            while (_active.Count > 0)
            {
                ActiveSegment oldest = _active[0];
                PlannedSegment planned = _plan.Segments[oldest.PlanIndex];

                if (rearDistance - (planned.StartDistance + planned.Length) < recycleBehind)
                {
                    break;
                }

                DespawnSegment(oldest);
                _active.RemoveAt(0);
            }

            // Spawn far enough ahead of the LEADER.
            float spawnUpTo = frontDistance + _config.SegmentsAheadOfRacer * segmentLength;
            while (_nextSegmentToSpawn < _plan.Segments.Count &&
                   _plan.Segments[_nextSegmentToSpawn].StartDistance <= spawnUpTo &&
                   _active.Count < MaxActiveSegments)
            {
                SpawnNextSegment();
            }
        }

        /// <summary>Single-racer convenience, for scenes with no race manager.</summary>
        public void UpdateStreaming(float racerDistance)
        {
            UpdateStreaming(racerDistance, racerDistance);
        }

        /// <summary>Releases everything back to the pool. Called when a race ends.</summary>
        public void TeardownAll()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                DespawnSegment(_active[i]);
            }

            _active.Clear();
            IsReady = false;

            if (collectibleAnimationDriver != null)
            {
                collectibleAnimationDriver.Clear();
            }
        }

        private float GetAverageSegmentLength()
        {
            if (_plan == null || _plan.Segments.Count == 0)
            {
                return 30f;
            }

            return _plan.Segments[0].Length;
        }

        /// <summary>
        /// Creates a few spare instances of every prefab the track uses, so the first time
        /// each one appears it comes from the pool rather than from Instantiate.
        /// </summary>
        private void Prewarm()
        {
            if (prewarmPerPrefab <= 0)
            {
                return;
            }

            var seen = new HashSet<int>();

            for (int i = 0; i < _plan.Segments.Count; i++)
            {
                PlannedSegment planned = _plan.Segments[i];

                if (seen.Add(planned.Prefab.GetInstanceID()))
                {
                    pool.Prewarm(planned.Prefab, 2);
                }

                TrackSegmentAuthoring authoring = planned.Authoring;

                IReadOnlyList<ObstaclePlacement> obstacles = authoring.Obstacles;
                for (int o = 0; o < obstacles.Count; o++)
                {
                    GameObject prefab = obstacles[o].IsValid ? obstacles[o].definition.Prefab : null;
                    if (prefab != null && seen.Add(prefab.GetInstanceID()))
                    {
                        pool.Prewarm(prefab, prewarmPerPrefab);
                    }
                }

                IReadOnlyList<CollectiblePlacement> collectibles = authoring.Collectibles;
                for (int c = 0; c < collectibles.Count; c++)
                {
                    GameObject prefab = collectibles[c].IsValid ? collectibles[c].definition.Prefab : null;
                    if (prefab != null && seen.Add(prefab.GetInstanceID()))
                    {
                        // Collectibles come in runs, so they need a deeper pool than obstacles.
                        pool.Prewarm(prefab, prewarmPerPrefab * 4);
                    }
                }
            }

            // P06: every world's skins and set piece, so a world change never hits Instantiate.
            IReadOnlyList<EdgePals.Worlds.WorldTheme> worlds = _plan.LegWorlds;
            for (int w = 0; w < worlds.Count; w++)
            {
                EdgePals.Worlds.WorldTheme world = worlds[w];
                if (world == null)
                {
                    continue;
                }

                for (int k = 0; k < world.ObstacleSkins.Count; k++)
                {
                    GameObject prefab = world.ObstacleSkins[k].prefab;
                    if (prefab != null && seen.Add(prefab.GetInstanceID()))
                    {
                        pool.Prewarm(prefab, prewarmPerPrefab);
                    }
                }

                for (int k = 0; k < world.CollectibleSkins.Count; k++)
                {
                    GameObject prefab = world.CollectibleSkins[k].prefab;
                    if (prefab != null && seen.Add(prefab.GetInstanceID()))
                    {
                        pool.Prewarm(prefab, prewarmPerPrefab * 4);
                    }
                }

                if (world.SignaturePrefab != null && seen.Add(world.SignaturePrefab.GetInstanceID()))
                {
                    pool.Prewarm(world.SignaturePrefab, 1);
                }
            }
        }

        private void SpawnNextSegment()
        {
            if (_nextSegmentToSpawn >= _plan.Segments.Count)
            {
                return;
            }

            PlannedSegment planned = _plan.Segments[_nextSegmentToSpawn];
            var position = new Vector3(0f, 0f, planned.StartDistance);

            ActiveSegment record = _segmentRecords.Count > 0 ? _segmentRecords.Pop() : new ActiveSegment();
            record.PlanIndex = _nextSegmentToSpawn;
            record.Spawned.Clear();
            record.Instance = pool.Get(planned.Prefab, position, Quaternion.identity, transform);

            PopulateSegment(record, planned);
            SpawnPowerUps(record, planned);
            SpawnSpecials(record, planned);

            if (planned.HasSignature && planned.World != null && planned.World.SignaturePrefab != null)
            {
                GameObject signature = pool.Get(planned.World.SignaturePrefab, position, Quaternion.identity, record.Instance.transform);
                if (signature != null)
                {
                    record.Spawned.Add(signature);
                }
            }

            _decorator?.Decorate(record.PlanIndex, planned, pool, transform, record.Spawned);

            _active.Add(record);
            _nextSegmentToSpawn++;
        }

        /// <summary>P12: golden paws and the hunt letter planned inside this segment (found paws are skipped).</summary>
        private void SpawnSpecials(ActiveSegment record, PlannedSegment planned)
        {
            if (_director == null)
            {
                return;
            }

            IReadOnlyList<PlannedSpecial> specials = _director.PlannedSpecials;
            float end = planned.StartDistance + planned.Length;
            while (_nextSpecial < specials.Count && specials[_nextSpecial].Distance < end)
            {
                PlannedSpecial special = specials[_nextSpecial++];
                if (special.Distance < planned.StartDistance || !_director.ShouldSpawn(special))
                {
                    continue;
                }

                GameObject prefab = special.Kind == SpecialPickupKind.Letter ? _director.LetterPrefab : _director.GoldenPawPrefab;
                var position = new Vector3(_config.GetLaneX(special.Lane), 0f, special.Distance);
                GameObject instance = pool.Get(prefab, position, Quaternion.identity, record.Instance.transform);
                if (instance == null)
                {
                    continue;
                }

                var pickup = instance.GetComponent<SpecialPickup>();
                if (pickup != null)
                {
                    pickup.Configure(special.Kind, special.Index);
                }

                record.Spawned.Add(instance);
            }
        }

        /// <summary>
        /// Spawns the power-up bubbles planned inside this segment. Bubbles are plan data, not
        /// segment data: their placement comes from the track seed and the validated rows.
        /// </summary>
        private void SpawnPowerUps(ActiveSegment record, PlannedSegment planned)
        {
            if (_director == null || _director.PowerUpBubblePrefab == null)
            {
                return;
            }

            IReadOnlyList<EdgePals.PowerUps.PlannedPowerUp> bubbles = _director.PlannedPowerUps;
            float end = planned.StartDistance + planned.Length;
            float height = _director.PowerUpCatalog != null ? _director.PowerUpCatalog.BubbleHeight : 1.1f;

            while (_nextPowerUp < bubbles.Count && bubbles[_nextPowerUp].Distance < end)
            {
                EdgePals.PowerUps.PlannedPowerUp bubble = bubbles[_nextPowerUp++];
                if (bubble.Distance < planned.StartDistance)
                {
                    continue;
                }

                var position = new Vector3(_config.GetLaneX(bubble.Lane), height, bubble.Distance);
                GameObject instance = pool.Get(_director.PowerUpBubblePrefab, position, Quaternion.identity, record.Instance.transform);
                if (instance == null)
                {
                    continue;
                }

                var pickup = instance.GetComponent<EdgePals.PowerUps.PowerUpBubble>();
                if (pickup != null)
                {
                    pickup.Configure(bubble.Definition);
                }

                record.Spawned.Add(instance);
            }
        }

        /// <summary>
        /// Spawns the obstacles and collectibles described by the segment's authoring data.
        /// Contents are pooled separately from the segment so the same obstacle instances are
        /// reused across the whole race.
        /// </summary>
        private void PopulateSegment(ActiveSegment record, PlannedSegment planned)
        {
            TrackSegmentAuthoring authoring = planned.Authoring;
            float segmentStart = planned.StartDistance;

            IReadOnlyList<ObstaclePlacement> obstacles = authoring.Obstacles;
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstaclePlacement placement = obstacles[i];
                if (!placement.IsValid || placement.definition.Prefab == null)
                {
                    continue;
                }

                var position = new Vector3(
                    _config.GetLaneX(placement.lane),
                    0f,
                    segmentStart + placement.distanceAlongSegment);

                // P06: the segment's world may re-skin the obstacle. Same collider, other visual.
                GameObject obstaclePrefab = planned.World != null
                    ? planned.World.GetObstaclePrefab(placement.definition.Kind, placement.definition.Prefab)
                    : placement.definition.Prefab;
                GameObject instance = pool.Get(obstaclePrefab, position, Quaternion.identity, record.Instance.transform);

                if (instance == null)
                {
                    continue;
                }

                var obstacle = instance.GetComponent<Obstacle>();
                if (obstacle != null)
                {
                    obstacle.Configure(placement.definition, _director);
                }

                var moving = instance.GetComponent<MovingObstacle>();
                if (moving != null)
                {
                    // The arrival offset comes from the same placement the validator read, so
                    // the toy cannot end up in a lane the track was not proved against.
                    moving.Configure(_config, _director, placement.lane, placement.arrivalLaneOffset);
                }

                record.Spawned.Add(instance);
            }

            IReadOnlyList<CollectiblePlacement> collectibles = authoring.Collectibles;
            for (int i = 0; i < collectibles.Count; i++)
            {
                CollectiblePlacement placement = collectibles[i];
                if (!placement.IsValid || placement.definition.Prefab == null)
                {
                    continue;
                }

                float laneX = _config.GetLaneX(placement.lane);
                float height = placement.GetHeight();
                GameObject collectiblePrefab = planned.World != null
                    ? planned.World.GetCollectiblePrefab(placement.definition.Kind, placement.definition.Prefab)
                    : placement.definition.Prefab;
                int count = placement.SafeCount;
                float spacing = placement.SafeSpacing;

                for (int item = 0; item < count; item++)
                {
                    float local = placement.distanceAlongSegment + item * spacing;

                    // Clip anything that overflows past the segment end; the validator warns
                    // about this, but a warning must never produce a floating collectible.
                    if (local > authoring.Length)
                    {
                        break;
                    }

                    var position = new Vector3(laneX, height, segmentStart + local);

                    GameObject instance = pool.Get(collectiblePrefab, position, Quaternion.identity, record.Instance.transform);

                    if (instance == null)
                    {
                        continue;
                    }

                    var collectible = instance.GetComponent<Collectible>();
                    if (collectible != null)
                    {
                        collectible.Configure(placement.definition, _director, collectibleAnimationDriver);
                    }

                    record.Spawned.Add(instance);
                }
            }
        }

        /// <summary>
        /// Returns a segment and its contents to the pool. Contents must be released before
        /// the segment, otherwise they would be reparented with it and leak out of the pool.
        /// </summary>
        private void DespawnSegment(ActiveSegment record)
        {
            for (int i = 0; i < record.Spawned.Count; i++)
            {
                pool.Release(record.Spawned[i]);
            }

            record.Spawned.Clear();
            pool.Release(record.Instance);
            record.Instance = null;

            _segmentRecords.Push(record);
        }
    }
}
