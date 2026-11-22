using System;
using System.Collections.Generic;
using EdgePals.Data;
using UnityEngine;

namespace EdgePals.PowerUps
{
    /// <summary>How often bubbles appear in one difficulty phase, and which ones.</summary>
    [Serializable]
    public sealed class PowerUpDensity
    {
        [Tooltip("Which phase of the track this applies to.")]
        public SegmentDifficulty difficulty;

        [Tooltip("Chance that a 30 m segment of this difficulty gets a bubble.")]
        [Range(0f, 1f)]
        public float chancePerSegment = 0.5f;

        [Tooltip("Relative weights per power-up, in the catalog's power-up order. Missing entries count as 1.")]
        public float[] weights = new float[0];
    }

    /// <summary>
    /// Every power-up and signature move, and the rules for placing bubbles on a track. One
    /// asset, referenced by the RaceDirector (placement) and every PowerUpController (effects).
    /// </summary>
    [CreateAssetMenu(menuName = "EdgePals/Power-Up Catalog", fileName = "PowerUpCatalog")]
    public sealed class PowerUpCatalog : ScriptableObject
    {
        [Tooltip("All power-ups. Their index is the id sent in race events.")]
        [SerializeField]
        private List<PowerUpDefinition> powerUps = new List<PowerUpDefinition>();

        [Tooltip("All signature moves. Their index is the id sent in race events.")]
        [SerializeField]
        private List<SignatureMoveDefinition> signatures = new List<SignatureMoveDefinition>();

        [Header("Placement")]
        [Tooltip("Bubble frequency and mix per difficulty phase.")]
        [SerializeField]
        private List<PowerUpDensity> densities = new List<PowerUpDensity>();

        [Tooltip("No bubbles on the first segments: the opening of a race is for learning the controls.")]
        [SerializeField]
        [Range(0, 10)]
        private int quietSegmentsAtStart = 2;

        [Tooltip("At least this many obstacle rows between two bubbles.")]
        [SerializeField]
        [Range(1, 20)]
        private int minRowsBetween = 3;

        [Tooltip("A bubble needs a gap between obstacle rows at least this many reaction distances long " +
                 "(TrackConfig.MinimumRowSpacing), so reaching for it never overlaps a dodge.")]
        [SerializeField]
        [Range(1f, 4f)]
        private float minGapInReactions = 1.5f;

        [Tooltip("Height of a bubble above the track, in metres.")]
        [SerializeField]
        [Range(0.3f, 3f)]
        private float bubbleHeight = 1.1f;

        public IReadOnlyList<PowerUpDefinition> PowerUps => powerUps;
        public IReadOnlyList<SignatureMoveDefinition> Signatures => signatures;
        public int QuietSegmentsAtStart => quietSegmentsAtStart;
        public int MinRowsBetween => minRowsBetween;
        public float MinGapInReactions => minGapInReactions;
        public float BubbleHeight => bubbleHeight;

        public PowerUpDensity GetDensity(SegmentDifficulty difficulty)
        {
            for (int i = 0; i < densities.Count; i++)
            {
                if (densities[i] != null && densities[i].difficulty == difficulty)
                {
                    return densities[i];
                }
            }

            return null;
        }

        public int IndexOf(PowerUpDefinition definition)
        {
            return powerUps.IndexOf(definition);
        }

        public int IndexOf(SignatureMoveDefinition definition)
        {
            return signatures.IndexOf(definition);
        }

        public PowerUpDefinition FindPowerUp(PowerUpEffect effect)
        {
            for (int i = 0; i < powerUps.Count; i++)
            {
                if (powerUps[i] != null && powerUps[i].Effect == effect)
                {
                    return powerUps[i];
                }
            }

            return null;
        }

        public SignatureMoveDefinition FindSignature(string moveId)
        {
            if (string.IsNullOrEmpty(moveId))
            {
                return null;
            }

            for (int i = 0; i < signatures.Count; i++)
            {
                if (signatures[i] != null && signatures[i].MoveId == moveId)
                {
                    return signatures[i];
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSet(List<PowerUpDefinition> allPowerUps, List<SignatureMoveDefinition> allSignatures,
            List<PowerUpDensity> placement)
        {
            powerUps = allPowerUps;
            signatures = allSignatures;
            densities = placement;
        }
#endif
    }
}
