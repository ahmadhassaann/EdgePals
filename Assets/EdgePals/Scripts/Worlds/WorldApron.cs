using System.Collections.Generic;
using EdgePals.Core;
using EdgePals.Gameplay;
using UnityEngine;

namespace EdgePals.Worlds
{
    /// <summary>
    /// The static ground behind the start line, one variant per world. Shows the variant of the
    /// world the race starts in (the first leg), so a snowy race does not start on grass.
    /// Runs after the RaceManager has prepared the track.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldApron : MonoBehaviour
    {
        [Tooltip("The world each apron variant belongs to (same order as Variants).")]
        [SerializeField]
        private WorldTheme[] worlds = new WorldTheme[0];

        [Tooltip("Apron variants. The first one is used for single-world (legacy) tracks.")]
        [SerializeField]
        private GameObject[] variants = new GameObject[0];

        public void Configure(WorldTheme[] variantWorlds, GameObject[] variantRoots)
        {
            worlds = variantWorlds ?? new WorldTheme[0];
            variants = variantRoots ?? new GameObject[0];
        }

        private void Start()
        {
            WorldTheme first = null;
            if (ServiceLocator.TryGet(out RaceDirector director) && director.Plan != null)
            {
                IReadOnlyList<WorldTheme> legs = director.Plan.LegWorlds;
                first = legs.Count > 0 ? legs[0] : null;
            }

            int chosen = 0;
            for (int i = 0; i < worlds.Length; i++)
            {
                if (worlds[i] != null && worlds[i] == first)
                {
                    chosen = i;
                    break;
                }
            }

            for (int i = 0; i < variants.Length; i++)
            {
                if (variants[i] != null)
                {
                    variants[i].SetActive(i == chosen);
                }
            }
        }
    }
}
