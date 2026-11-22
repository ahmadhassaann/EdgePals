using System.Collections.Generic;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Pets;
using UnityEngine;

namespace EdgePals.UI
{
    /// <summary>
    /// The 3D stage behind the menus (P10): the pets (display prefabs - the look and the rig,
    /// no racing parts) on a toy podium in the meadow, each wearing its saved outfit.
    ///   Home: the chosen pet idles on the podium.
    ///   Carousel: all pets on a turntable, the selected one in front (pet select).
    ///   Wardrobe: one pet, bigger, turned by dragging.
    /// Locked pets are shown as dark silhouettes. Animation uses unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuStage : MonoBehaviour
    {
        public enum Mode
        {
            Home = 0,
            Carousel = 1,
            Wardrobe = 2,
            Trophies = 3
        }

        private sealed class StagePet
        {
            public PetDefinition Definition;
            public Transform Root;
            public PetRigAnimator Rig;
            public PetCosmetics Cosmetics;
            public PetFur Fur;
            public float PoseTimer;
            public bool Locked;
        }

        [Tooltip("Where the featured pet stands (top of the podium).")]
        [SerializeField]
        private Transform podiumSpot;

        [Tooltip("P12: the trophy shelf, shown instead of the pets on the Trophies screen.")]
        [SerializeField]
        private TrophyShelf trophyShelf;

        [Tooltip("Turntable radius for pet select, metres.")]
        [SerializeField]
        private float carouselRadius = 3.4f;

        [Tooltip("Scale of the pet in the wardrobe (closer look).")]
        [SerializeField]
        private float wardrobeScale = 1.3f;

        [Tooltip("Degrees per second the carousel turns towards the selected pet.")]
        [SerializeField]
        private float carouselSpeed = 360f;

        private static readonly Color Silhouette = new Color(0.16f, 0.14f, 0.22f);

        private readonly List<StagePet> _pets = new List<StagePet>(4);
        private Mode _mode = Mode.Home;
        private int _selected;
        private float _carouselAngle;
        private float _wardrobeYaw;

        public Mode CurrentMode => _mode;

        public int PetCount => _pets.Count;

        public void EditorSetup(Transform spot)
        {
            podiumSpot = spot;
        }

        public void EditorSetShelf(TrophyShelf shelf)
        {
            trophyShelf = shelf;
        }

        public TrophyShelf Shelf => trophyShelf;

        /// <summary>P12: the trophy shelf takes the stage (the pets step aside).</summary>
        public void ShowTrophies()
        {
            _mode = Mode.Trophies;
            Layout();
        }

        /// <summary>Puts every pet on the stage (once).</summary>
        public void Build(PetCatalog catalog)
        {
            if (_pets.Count > 0 || catalog == null)
            {
                return;
            }

            for (int i = 0; i < catalog.Pets.Count; i++)
            {
                PetDefinition pet = catalog.Pets[i];
                GameObject prefab = pet != null ? pet.DisplayPrefab : null;
                if (prefab == null)
                {
                    continue;
                }

                GameObject instance = Instantiate(prefab, transform);
                instance.name = "Stage_" + pet.PetId;
                var stagePet = new StagePet
                {
                    Definition = pet,
                    Root = instance.transform,
                    Rig = instance.GetComponent<PetRigAnimator>(),
                    Cosmetics = instance.GetComponent<PetCosmetics>(),
                    Fur = instance.GetComponent<PetFur>()
                };

                if (stagePet.Rig != null)
                {
                    stagePet.Rig.ForcedPose = PetPose.Idle;
                }

                if (stagePet.Cosmetics != null)
                {
                    stagePet.Cosmetics.Bind(pet.PetId);
                }

                _pets.Add(stagePet);
            }
        }

        public int IndexOf(string petId)
        {
            for (int i = 0; i < _pets.Count; i++)
            {
                if (_pets[i].Definition.PetId == petId)
                {
                    return i;
                }
            }

            return -1;
        }

        public PetDefinition PetAt(int index)
        {
            return index >= 0 && index < _pets.Count ? _pets[index].Definition : null;
        }

        public PetCosmetics CosmeticsOf(string petId)
        {
            int i = IndexOf(petId);
            return i >= 0 ? _pets[i].Cosmetics : null;
        }

        public void ShowHome(string petId)
        {
            _mode = Mode.Home;
            _selected = Mathf.Max(0, IndexOf(petId));
            Layout();
        }

        public void ShowCarousel(int index)
        {
            bool entering = _mode != Mode.Carousel;
            _mode = Mode.Carousel;
            _selected = Mathf.Clamp(index, 0, Mathf.Max(0, _pets.Count - 1));
            if (entering)
            {
                _carouselAngle = TargetAngle();
            }

            Layout();
        }

        public void ShowWardrobe(string petId)
        {
            _mode = Mode.Wardrobe;
            _selected = Mathf.Max(0, IndexOf(petId));
            _wardrobeYaw = 0f;
            Layout();
        }

        /// <summary>Wardrobe: turn the pet by a drag.</summary>
        public void Rotate(float degrees)
        {
            _wardrobeYaw += degrees;
        }

        /// <summary>Dark silhouette for a pet not unlocked yet.</summary>
        public void SetLocked(string petId, bool locked)
        {
            int i = IndexOf(petId);
            if (i < 0 || _pets[i].Locked == locked)
            {
                return;
            }

            _pets[i].Locked = locked;
            if (locked && _pets[i].Fur != null)
            {
                _pets[i].Fur.SetTint(Silhouette);
            }
            else if (_pets[i].Cosmetics != null)
            {
                if (_pets[i].Fur != null)
                {
                    _pets[i].Fur.SetTint(Color.white);
                }

                _pets[i].Cosmetics.ClearPreviews();
            }
        }

        /// <summary>A happy little cheer (pet chosen).</summary>
        public void Cheer(string petId, float seconds = 1.4f)
        {
            SetPose(petId, PetPose.Cheer, seconds);
        }

        /// <summary>Shows the pet's victory dance for a moment (wardrobe dance preview).</summary>
        public void Dance(string petId, float seconds = 3f)
        {
            SetPose(petId, PetPose.Dance, seconds);
        }

        private void SetPose(string petId, PetPose pose, float seconds)
        {
            int i = IndexOf(petId);
            if (i < 0 || _pets[i].Rig == null)
            {
                return;
            }

            _pets[i].Rig.ForcedPose = pose;
            _pets[i].PoseTimer = seconds;
        }

        private float TargetAngle()
        {
            return _pets.Count > 0 ? -_selected * 360f / _pets.Count : 0f;
        }

        private void Layout()
        {
            for (int i = 0; i < _pets.Count; i++)
            {
                bool visible = _mode == Mode.Carousel || _mode != Mode.Trophies && i == _selected;
                if (_pets[i].Root.gameObject.activeSelf != visible)
                {
                    _pets[i].Root.gameObject.SetActive(visible);
                }
            }

            if (trophyShelf != null && trophyShelf.gameObject.activeSelf != (_mode == Mode.Trophies))
            {
                trophyShelf.gameObject.SetActive(_mode == Mode.Trophies);
            }

            Place(Time.unscaledDeltaTime, true);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _pets.Count; i++)
            {
                StagePet pet = _pets[i];
                if (pet.PoseTimer > 0f)
                {
                    pet.PoseTimer -= dt;
                    if (pet.PoseTimer <= 0f && pet.Rig != null)
                    {
                        pet.Rig.ForcedPose = PetPose.Idle;
                    }
                }
            }

            Place(dt, false);
        }

        private void Place(float dt, bool snap)
        {
            if (podiumSpot == null || _pets.Count == 0 || _mode == Mode.Trophies)
            {
                return;
            }

            Vector3 spot = podiumSpot.position;
            Quaternion facing = podiumSpot.rotation;
            switch (_mode)
            {
                case Mode.Carousel:
                    float target = TargetAngle();
                    _carouselAngle = snap ? target : Mathf.MoveTowardsAngle(_carouselAngle, target, carouselSpeed * dt);
                    // The turntable stands behind the podium; the selected pet comes round to the front (the podium).
                    Vector3 centre = spot + facing * new Vector3(0f, 0f, -carouselRadius);
                    for (int i = 0; i < _pets.Count; i++)
                    {
                        float angle = (_carouselAngle + i * 360f / _pets.Count) * Mathf.Deg2Rad;
                        Vector3 offset = facing * new Vector3(Mathf.Sin(angle) * carouselRadius, 0f, Mathf.Cos(angle) * carouselRadius);
                        _pets[i].Root.SetPositionAndRotation(centre + offset, facing);
                        _pets[i].Root.localScale = Vector3.one;
                    }

                    break;
                case Mode.Wardrobe:
                    _pets[_selected].Root.SetPositionAndRotation(spot, facing * Quaternion.Euler(0f, _wardrobeYaw, 0f));
                    _pets[_selected].Root.localScale = Vector3.one * wardrobeScale;
                    break;
                default:
                    _pets[_selected].Root.SetPositionAndRotation(spot, facing);
                    _pets[_selected].Root.localScale = Vector3.one;
                    break;
            }
        }
    }
}
