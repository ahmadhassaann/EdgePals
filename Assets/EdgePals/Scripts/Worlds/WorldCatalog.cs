using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>
    /// Every world in the game. The race scene holds each world's backdrop, weather and start
    /// apron, so any track can be raced in it; menus (P08/P10) list worlds from here.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/World Catalog", fileName = "WorldCatalog")]
    public sealed class WorldCatalog : ScriptableObject
    {
        [Tooltip("All worlds, in the order they unlock.")]
        [SerializeField]
        private List<WorldTheme> worlds = new List<WorldTheme>();

        public IReadOnlyList<WorldTheme> Worlds => worlds;

        public WorldTheme Find(string worldId)
        {
            for (int i = 0; i < worlds.Count; i++)
            {
                if (worlds[i] != null && worlds[i].WorldId == worldId)
                {
                    return worlds[i];
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<WorldTheme> allWorlds)
        {
            worlds = allWorlds ?? new List<WorldTheme>();
        }
#endif
    }
}
