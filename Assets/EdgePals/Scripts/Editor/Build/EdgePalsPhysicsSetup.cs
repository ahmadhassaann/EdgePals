using EdgePals.Core;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P16: creates the Racer and TrackTrigger layers and sets the collision matrix so the only
    /// pairs physics ever tests are pet-versus-track (Default keeps colliding with everything, so
    /// anything not yet on a layer still works). Also caps the physics catch-up after a long
    /// frame. Pets and track triggers put themselves on these layers in Awake
    /// (<see cref="PhysicsLayers"/>).
    /// </summary>
    public static class EdgePalsPhysicsSetup
    {
        private const int RacerLayer = 8;
        private const int TrackTriggerLayer = 9;

        [MenuItem("Tools/EdgePals/Build/Configure Physics Layers", priority = 120)]
        public static void Configure()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            SetLayer(layers, RacerLayer, PhysicsLayers.RacerName);
            SetLayer(layers, TrackTriggerLayer, PhysicsLayers.TrackTriggerName);
            tagManager.ApplyModifiedPropertiesWithoutUndo();

            int racer = LayerMask.NameToLayer(PhysicsLayers.RacerName);
            int trigger = LayerMask.NameToLayer(PhysicsLayers.TrackTriggerName);
            for (int other = 0; other < 32; other++)
            {
                // Racer meets TrackTrigger and Default only; TrackTrigger meets Racer and Default only.
                bool racerHits = other == trigger || other == 0;
                bool triggerHits = other == racer || other == 0;
                Physics.IgnoreLayerCollision(racer, other, !racerHits);
                Physics.IgnoreLayerCollision(trigger, other, !triggerHits);
            }

            // A long frame on a slow phone must not trigger a cascade of physics steps.
            // (Written to ProjectSettings/TimeManager.asset; setting Time.maximumDeltaTime alone is not saved.)
            var timeManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            timeManager.FindProperty("Maximum Allowed Timestep").floatValue = 0.1f;
            timeManager.ApplyModifiedPropertiesWithoutUndo();
            Time.maximumDeltaTime = 0.1f;

            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Physics: layers Racer (" + racer + ") and TrackTrigger (" + trigger +
                      "); only Racer x TrackTrigger (and Default) collide; fixed step " + Time.fixedDeltaTime +
                      " s, max catch-up 0.1 s.");
        }

        private static void SetLayer(SerializedProperty layers, int index, string name)
        {
            SerializedProperty slot = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(slot.stringValue))
            {
                slot.stringValue = name;
            }
            else if (slot.stringValue != name)
            {
                Debug.LogWarning("[EdgePals] Layer " + index + " is already '" + slot.stringValue + "'; '" + name + "' was not set.");
            }
        }
    }
}
