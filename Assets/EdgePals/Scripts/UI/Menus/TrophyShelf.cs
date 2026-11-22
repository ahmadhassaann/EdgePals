using System.Collections.Generic;
using EdgePals.Progression;
using EdgePals.Session;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// The 3D trophy shelf on the main menu stage (P12): one spot per cup, showing the best
    /// trophy won there - gold, silver, bronze, or a ribbon - and an empty stand until then.
    /// Built by the menu builder; coloured here with a property block (no new materials).
    /// </summary>
    public sealed class TrophyShelf : MonoBehaviour
    {
        [Tooltip("One spot per cup, in cup order. Each has a 'Trophy' and a 'Ribbon' child.")]
        [SerializeField]
        private List<Transform> spots = new List<Transform>();

        [Tooltip("Ribbon, bronze, silver and gold colours.")]
        [SerializeField]
        private Color[] tierColours =
        {
            new Color(0.45f, 0.86f, 0.70f), new Color(0.80f, 0.50f, 0.25f), new Color(0.80f, 0.84f, 0.92f), new Color(1f, 0.80f, 0.20f)
        };

        [Tooltip("Turn speed of each trophy, degrees per second.")]
        [SerializeField]
        private float spinDegreesPerSecond = 30f;

        private MaterialPropertyBlock _block;

        public int SpotCount => spots.Count;

        public void EditorSetup(List<Transform> shelfSpots)
        {
            spots = shelfSpots;
        }

        /// <summary>Shows each cup's best trophy. Returns how many cups have one.</summary>
        public int Refresh(ProfileService profile, SessionCatalog catalog)
        {
            if (profile == null || catalog == null)
            {
                return 0;
            }

            _block = _block ?? new MaterialPropertyBlock();
            int won = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                CupDefinition cup = i < catalog.Cups.Count ? catalog.Cups[i] : null;
                int best = cup != null ? profile.BestTrophy(cup.CupId) : -1;
                Transform trophy = spots[i].Find("Trophy");
                Transform ribbon = spots[i].Find("Ribbon");
                bool cupTrophy = best >= (int)TrophyTier.Bronze;
                if (trophy != null)
                {
                    trophy.gameObject.SetActive(cupTrophy);
                    if (cupTrophy)
                    {
                        Tint(trophy, tierColours[Mathf.Clamp(best, 0, tierColours.Length - 1)]);
                    }
                }

                if (ribbon != null)
                {
                    ribbon.gameObject.SetActive(best == (int)TrophyTier.Ribbon);
                    Tint(ribbon, tierColours[0]);
                }

                won += best >= 0 ? 1 : 0;
            }

            return won;
        }

        private void Tint(Transform root, Color colour)
        {
            _block.SetColor("_BaseColor", colour);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.SetPropertyBlock(_block);
            }
        }

        private void Update()
        {
            float step = spinDegreesPerSecond * Time.unscaledDeltaTime;
            for (int i = 0; i < spots.Count; i++)
            {
                Transform trophy = spots[i].Find("Trophy");
                if (trophy != null && trophy.gameObject.activeSelf)
                {
                    trophy.Rotate(0f, step, 0f, Space.Self);
                }
            }
        }
    }
}
