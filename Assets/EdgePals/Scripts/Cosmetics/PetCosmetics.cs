using EdgePals.Pets;
using EdgePals.Player;
using UnityEngine;

namespace EdgePals.Cosmetics
{
    /// <summary>
    /// Dresses a pet in its wardrobe items (P10), the same way in the menus, the race and on
    /// the podium: hats, glasses and neckwear on the pet's attach points (AP_Head, AP_Eyes,
    /// AP_Neck), the fur colour on its fur material, a trail ribbon from AP_Tail, and the
    /// victory dance. Purely visual - nothing here touches handling.
    ///
    /// In a race only the player's own pet dresses up (rivals stay plain). Menus call
    /// <see cref="Bind"/> for display pets and <see cref="Preview"/> to try an item on.
    /// Work happens only when the outfit changes, never per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PetCosmetics : MonoBehaviour
    {
        public const string HeadPoint = "AP_Head";
        public const string EyesPoint = "AP_Eyes";
        public const string NeckPoint = "AP_Neck";
        public const string BackPoint = "AP_Back";
        public const string TailPoint = "AP_Tail";

        private const int SlotCount = 6;

        [Tooltip("Dress up automatically from the save when this is the player's racing pet.")]
        [SerializeField]
        private bool dressPlayerRacer = true;

        [Tooltip("Catalog used when no CosmeticsService is registered yet (a scene played on its own).")]
        [SerializeField]
        private CosmeticCatalog fallbackCatalog;

        private readonly GameObject[] _instances = new GameObject[SlotCount];
        private readonly CosmeticItemDefinition[] _shown = new CosmeticItemDefinition[SlotCount];
        private readonly CosmeticItemDefinition[] _preview = new CosmeticItemDefinition[SlotCount];
        private readonly bool[] _previewing = new bool[SlotCount];
        private Transform _head;
        private Transform _eyes;
        private Transform _neck;
        private Transform _tail;
        private PetFur _fur;
        private PetRigAnimator _rig;
        private TrailRenderer _trail;
        private CosmeticsService _service;
        private string _petId;
        private bool _started;

        /// <summary>The pet whose saved outfit this shows, or empty.</summary>
        public string PetId => _petId;

        public void EditorSetup(CosmeticCatalog catalog)
        {
            fallbackCatalog = catalog;
        }

        private void Awake()
        {
            _head = FindDeep(transform, HeadPoint);
            _eyes = FindDeep(transform, EyesPoint);
            _neck = FindDeep(transform, NeckPoint);
            _tail = FindDeep(transform, TailPoint);
            _fur = GetComponent<PetFur>();
            _rig = GetComponent<PetRigAnimator>();
        }

        private void Start()
        {
            _started = true;
            var runner = GetComponent<RunnerController>();
            if (dressPlayerRacer && runner != null && runner.IsPlayerControlled && runner.Pet != null && string.IsNullOrEmpty(_petId))
            {
                Bind(runner.Pet.PetId);
            }
            else if (!string.IsNullOrEmpty(_petId))
            {
                Refresh();
            }
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                _service.Changed -= Refresh;
            }
        }

        /// <summary>Shows (and follows) the saved outfit of <paramref name="petId"/>.</summary>
        public void Bind(string petId)
        {
            _petId = petId;
            if (_service == null)
            {
                _service = CosmeticsService.Ensure(fallbackCatalog);
                _service.Changed += Refresh;
            }

            if (_started || isActiveAndEnabled)
            {
                Refresh();
            }
        }

        /// <summary>
        /// P11: shows another player's outfit (item ids per slot, as sent by the room) instead of
        /// this phone's saved one. Unknown ids are skipped.
        /// </summary>
        public void ShowOutfit(string[] itemIds)
        {
            if (_service == null)
            {
                _service = CosmeticsService.Ensure(fallbackCatalog);
            }

            CosmeticCatalog catalog = _service.Catalog != null ? _service.Catalog : fallbackCatalog;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                string id = itemIds != null && slot < itemIds.Length ? itemIds[slot] : null;
                _previewing[slot] = true;
                _preview[slot] = catalog != null ? catalog.Find(id) : null;
            }

            dressPlayerRacer = false;
            Refresh();
        }

        /// <summary>Try an item on without equipping it (wardrobe). Null shows the slot empty.</summary>
        public void Preview(CosmeticSlot slot, CosmeticItemDefinition item)
        {
            _previewing[(int)slot] = true;
            _preview[(int)slot] = item;
            Refresh();
        }

        public void ClearPreviews()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                _previewing[i] = false;
                _preview[i] = null;
            }

            Refresh();
        }

        /// <summary>Re-applies the outfit (saved items, with any previews on top).</summary>
        public void Refresh()
        {
            if (this == null)
            {
                return;
            }

            for (int slot = 0; slot < SlotCount; slot++)
            {
                CosmeticItemDefinition item = _previewing[slot] ? _preview[slot]
                    : _service != null ? _service.Equipped(_petId, (CosmeticSlot)slot) : null;
                if (item == _shown[slot])
                {
                    continue;
                }

                _shown[slot] = item;
                Apply((CosmeticSlot)slot, item);
            }
        }

        /// <summary>What is showing in a slot right now (for tests and the wardrobe).</summary>
        public CosmeticItemDefinition Showing(CosmeticSlot slot)
        {
            return _shown[(int)slot];
        }

        private void Apply(CosmeticSlot slot, CosmeticItemDefinition item)
        {
            switch (slot)
            {
                case CosmeticSlot.Hat:
                    Attach(slot, item, _head);
                    break;
                case CosmeticSlot.Glasses:
                    Attach(slot, item, _eyes);
                    break;
                case CosmeticSlot.Neck:
                    Attach(slot, item, _neck);
                    break;
                case CosmeticSlot.FurColour:
                    if (_fur != null)
                    {
                        _fur.SetTint(item != null ? item.ColorA : Color.white);
                    }

                    break;
                case CosmeticSlot.Trail:
                    ApplyTrail(item);
                    break;
                case CosmeticSlot.Dance:
                    if (_rig != null)
                    {
                        if (item != null)
                        {
                            _rig.Dance = item.Dance;
                        }
                        else
                        {
                            _rig.ResetDance();
                        }
                    }

                    break;
            }
        }

        private void Attach(CosmeticSlot slot, CosmeticItemDefinition item, Transform point)
        {
            int i = (int)slot;
            if (_instances[i] != null)
            {
                Destroy(_instances[i]);
                _instances[i] = null;
            }

            if (item == null || item.Prefab == null || point == null)
            {
                return;
            }

            _instances[i] = Instantiate(item.Prefab, point, false);
            _instances[i].name = item.ItemId;
        }

        private void ApplyTrail(CosmeticItemDefinition item)
        {
            if (item == null)
            {
                if (_trail != null)
                {
                    _trail.emitting = false;
                    _trail.enabled = false;
                }

                return;
            }

            if (_trail == null)
            {
                if (_tail == null)
                {
                    return;
                }

                var holder = new GameObject("CosmeticTrail");
                holder.transform.SetParent(_tail, false);
                _trail = holder.AddComponent<TrailRenderer>();
                _trail.time = 0.35f;
                _trail.minVertexDistance = 0.15f;
                _trail.widthMultiplier = 0.22f;
                _trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
                _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _trail.receiveShadows = false;
                _trail.numCapVertices = 2;
                CosmeticCatalog catalog = _service != null ? _service.Catalog : fallbackCatalog;
                if (catalog != null && catalog.TrailMaterial != null)
                {
                    _trail.sharedMaterial = catalog.TrailMaterial;
                }
            }

            _trail.colorGradient = item.Rainbow ? Rainbow() : TwoColour(item.ColorA, item.ColorB);
            _trail.enabled = true;
            _trail.emitting = true;
            _trail.Clear();
        }

        private static Gradient TwoColour(Color a, Color b)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Gradient Rainbow()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.45f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.82f, 0.3f), 0.25f),
                    new GradientColorKey(new Color(0.45f, 0.86f, 0.6f), 0.5f), new GradientColorKey(new Color(0.4f, 0.7f, 1f), 0.75f),
                    new GradientColorKey(new Color(0.72f, 0.55f, 0.95f), 1f)
                },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
