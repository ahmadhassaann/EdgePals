using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>
    /// The segment that marks a border between two worlds: a bridge into the river, an ice
    /// tunnel into the snow, a sand gate, a warm cave. A gateway segment has no obstacles, a
    /// coin arc, and a big arch with the destination world's icon. The WorldBlender cross-fades
    /// the two worlds while the camera crosses it.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Gateway", fileName = "Gateway_New")]
    public sealed class GatewayDefinition : ScriptableObject
    {
        [Tooltip("Stable id, e.g. 'bridge_to_river'.")]
        [SerializeField]
        private string gatewayId = "gateway";

        [Tooltip("Segment prefab with a TrackSegmentAuthoring (no obstacles) and the arch.")]
        [SerializeField]
        private GameObject segmentPrefab;

        [Tooltip("Only used when coming from this world. Leave empty for 'from any world'.")]
        [SerializeField]
        private WorldTheme fromWorld;

        [Tooltip("The world this gateway leads into.")]
        [SerializeField]
        private WorldTheme toWorld;

        public string GatewayId => gatewayId;
        public GameObject SegmentPrefab => segmentPrefab;
        public WorldTheme FromWorld => fromWorld;
        public WorldTheme ToWorld => toWorld;

#if UNITY_EDITOR
        public void EditorSetup(string id, GameObject prefab, WorldTheme from, WorldTheme to)
        {
            gatewayId = id;
            segmentPrefab = prefab;
            fromWorld = from;
            toWorld = to;
        }
#endif
    }
}
