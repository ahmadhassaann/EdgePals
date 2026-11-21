using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// Opt-in removal of the leftover Unity URP template content.
    ///
    /// This is deliberately NOT part of the normal setup flow, because it deletes assets.
    /// It exists so the cleanup is a single deliberate action with an explicit confirmation
    /// rather than something that happens silently during setup.
    /// </summary>
    public static class EdgePalsTemplateCleanup
    {
        /// <summary>Assets shipped by the URP blank template that EdgePals does not use.</summary>
        private static readonly string[] TemplateAssets =
        {
            "Assets/TutorialInfo",
            "Assets/Readme.asset",
            "Assets/Scenes"
        };

        [MenuItem("Tools/EdgePals/Cleanup/Remove URP Template Sample Content", priority = 100)]
        public static void RemoveTemplateContent()
        {
            var existing = new List<string>();
            foreach (string path in TemplateAssets)
            {
                if (AssetDatabase.LoadAssetAtPath<Object>(path) != null || AssetDatabase.IsValidFolder(path))
                {
                    existing.Add(path);
                }
            }

            if (existing.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "EdgePals - Template Cleanup",
                    "No Unity template content was found. Nothing to remove.",
                    "OK");
                return;
            }

            bool confirmed = EdgePalsBuildAll.SkipConfirmation || EditorUtility.DisplayDialog(
                "EdgePals - Delete Template Content?",
                "The following will be PERMANENTLY DELETED from the project:\n\n  " +
                string.Join("\n  ", existing.ToArray()) +
                "\n\nThis includes the template SampleScene and Readme.\n" +
                "EdgePals scenes in Assets/EdgePals/Scenes are not affected.\n\n" +
                "This cannot be undone from the Editor.",
                "Delete",
                "Cancel");

            if (!confirmed)
            {
                return;
            }

            var failed = new List<string>();
            AssetDatabase.DeleteAssets(existing.ToArray(), failed);
            AssetDatabase.Refresh();

            if (failed.Count > 0)
            {
                Debug.LogWarning("[EdgePals] Could not delete: " + string.Join(", ", failed.ToArray()));
            }
            else
            {
                Debug.Log("[EdgePals] Removed Unity URP template sample content.");
            }
        }
    }
}
