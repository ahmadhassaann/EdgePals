using System.Collections.Generic;
using EdgePals.Utilities;
using UnityEngine;

namespace EdgePals.Progression
{
    /// <summary>
    /// Every daily mission (P12). <see cref="PickForDay"/> chooses three of different kinds,
    /// deterministically from the date, so a day's missions never change when the app restarts.
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Progression/Mission Pool", fileName = "MissionPool")]
    public sealed class MissionPool : ScriptableObject
    {
        public const int PerDay = 3;

        [Tooltip("All missions that can come up.")]
        [SerializeField]
        private List<MissionDefinition> missions = new List<MissionDefinition>();

        public IReadOnlyList<MissionDefinition> Missions => missions;

        public MissionDefinition Find(string missionId)
        {
            for (int i = 0; i < missions.Count; i++)
            {
                if (missions[i] != null && missions[i].MissionId == missionId)
                {
                    return missions[i];
                }
            }

            return null;
        }

        /// <summary>Three missions of three different kinds for the day <paramref name="dayKey"/> (yyyymmdd).</summary>
        public void PickForDay(int dayKey, List<MissionDefinition> picked)
        {
            picked.Clear();
            if (missions.Count == 0)
            {
                return;
            }

            var random = new SeededRandom(SeedUtility.Combine(dayKey, SeedUtility.StableHash("missions")));
            int start = random.Range(0, missions.Count);
            int step = 1 + random.Range(0, Mathf.Max(1, missions.Count - 1));
            for (int n = 0; n < missions.Count * 2 && picked.Count < PerDay; n++)
            {
                MissionDefinition candidate = missions[(start + n * step) % missions.Count];
                if (candidate == null || picked.Contains(candidate) || SameKind(picked, candidate.Kind))
                {
                    continue;
                }

                picked.Add(candidate);
            }

            // Small pools: fill with any not yet picked.
            for (int i = 0; i < missions.Count && picked.Count < PerDay; i++)
            {
                if (missions[i] != null && !picked.Contains(missions[i]))
                {
                    picked.Add(missions[i]);
                }
            }
        }

        private static bool SameKind(List<MissionDefinition> picked, MissionKind kind)
        {
            for (int i = 0; i < picked.Count; i++)
            {
                if (picked[i].Kind == kind)
                {
                    return true;
                }
            }

            return false;
        }

        public void EditorSet(List<MissionDefinition> all)
        {
            missions = all;
        }
    }
}
