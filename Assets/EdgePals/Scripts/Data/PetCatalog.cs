using System.Collections.Generic;
using UnityEngine;

namespace EdgePals.Data
{
    /// <summary>Every pet in the game, and which one a new player starts with.</summary>
    [CreateAssetMenu(menuName = "EdgePals/Pet Catalog", fileName = "PetCatalog")]
    public sealed class PetCatalog : ScriptableObject
    {
        [Tooltip("All pets, in menu order.")]
        [SerializeField]
        private List<PetDefinition> pets = new List<PetDefinition>();

        [Tooltip("The pet a new profile starts with (the mascot).")]
        [SerializeField]
        private PetDefinition defaultPet;

        public IReadOnlyList<PetDefinition> Pets => pets;

        public PetDefinition DefaultPet => defaultPet != null ? defaultPet : (pets.Count > 0 ? pets[0] : null);

        /// <summary>The pet with this id, or null.</summary>
        public PetDefinition Find(string petId)
        {
            for (int i = 0; i < pets.Count; i++)
            {
                if (pets[i] != null && pets[i].PetId == petId)
                {
                    return pets[i];
                }
            }

            return null;
        }

        /// <summary>Fills <paramref name="rivals"/> with up to <paramref name="count"/> pets other than the player's, in catalog order.</summary>
        public void GetRivals(PetDefinition player, int count, List<PetDefinition> rivals)
        {
            rivals.Clear();
            for (int i = 0; i < pets.Count && rivals.Count < count; i++)
            {
                if (pets[i] != null && pets[i] != player)
                {
                    rivals.Add(pets[i]);
                }
            }
        }

#if UNITY_EDITOR
        public void EditorSet(List<PetDefinition> allPets, PetDefinition startingPet)
        {
            pets = allPets;
            defaultPet = startingPet;
        }
#endif
    }
}
