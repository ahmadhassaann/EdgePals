using System.Collections.Generic;
using EdgePals.Cosmetics;
using EdgePals.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EdgePals.UI
{
    /// <summary>
    /// The wardrobe (P10): pick a pet, then a tab (Hats, Glasses, Scarves, Fur, Trails,
    /// Dances). Tapping an item tries it on the 3D pet (drag to turn it); the big button then
    /// buys it with Paw Coins (earned only), wears it, or takes it off. Items show their price,
    /// a tick when owned, a ring when worn, a star lock when they need more stars, and a "new"
    /// badge until their tab has been looked at.
    /// </summary>
    public sealed class WardrobeScreen : MenuScreen
    {
        private const int Tabs = 6;

        private RectTransform _petContent;
        private HudButton _petTemplate;
        private readonly List<HudButton> _petButtons = new List<HudButton>(4);
        private readonly List<string> _petIds = new List<string>(4);
        private readonly HudButton[] _tabs = new HudButton[Tabs];
        private RectTransform _itemContent;
        private HudButton _itemTemplate;
        private readonly List<HudButton> _itemCards = new List<HudButton>(8);
        private readonly List<CosmeticItemDefinition> _items = new List<CosmeticItemDefinition>(8);
        private TMP_Text _detailName;
        private TMP_Text _hint;
        private HudButton _action;
        private Image _actionIcon;
        private string _petId;
        private CosmeticSlot _slot;
        private CosmeticItemDefinition _selected;
        private PetCosmetics _preview;

        public CosmeticSlot Slot => _slot;

        public CosmeticItemDefinition Selected => _selected;

        public string PetId => _petId;

        protected override void OnAttach()
        {
            _petContent = Part<RectTransform>("Pets");
            _petTemplate = Part<HudButton>("Pets/PetTemplate");
            _petTemplate.gameObject.SetActive(false);
            for (int i = 0; i < Tabs; i++)
            {
                var slot = (CosmeticSlot)i;
                _tabs[i] = Button("Tabs/Tab" + i, () => SelectTab(slot));
            }

            _itemContent = Part<RectTransform>("Items/Viewport/Content");
            _itemTemplate = Part<HudButton>("Items/Viewport/Content/ItemTemplate");
            _itemTemplate.gameObject.SetActive(false);
            _detailName = Part<TMP_Text>("Detail/Name");
            _hint = Part<TMP_Text>("Detail/Hint");
            _action = Button("Detail/Action", Act);
            _actionIcon = Part<Image>("Detail/Action/Art/Icon");
            Button("Back", () => Router.Back());
            var swipe = Part<SwipeArea>("Swipe");
            if (swipe != null)
            {
                swipe.Dragged += dx => Ctx.Stage.Rotate(-dx * 0.5f);
            }

            Ctx.Cosmetics.Changed += RefreshItems;
        }

        private void OnDestroy()
        {
            if (Ctx != null && Ctx.Cosmetics != null)
            {
                Ctx.Cosmetics.Changed -= RefreshItems;
            }
        }

        protected override void OnShow(object argument)
        {
            BuildPetButtons();
            PetDefinition selected = Ctx.Profile.SelectedPet;
            SelectPet(selected != null ? selected.PetId : _petIds.Count > 0 ? _petIds[0] : string.Empty);
            SelectTab(CosmeticSlot.Hat);
        }

        protected override void OnHide()
        {
            Ctx.Cosmetics.MarkSlotSeen(_slot);
            if (_preview != null)
            {
                _preview.ClearPreviews();
            }
        }

        // -----------------------------------------------------------------
        // Pets and tabs
        // -----------------------------------------------------------------

        private void BuildPetButtons()
        {
            for (int i = 0; i < _petButtons.Count; i++)
            {
                Destroy(_petButtons[i].gameObject);
            }

            _petButtons.Clear();
            _petIds.Clear();
            if (Ctx.Pets == null)
            {
                return;
            }

            foreach (PetDefinition pet in Ctx.Pets.Pets)
            {
                if (pet == null || !Ctx.Profile.IsPetUnlocked(pet))
                {
                    continue;
                }

                HudButton button = Instantiate(_petTemplate, _petContent);
                button.gameObject.SetActive(true);
                button.transform.Find("Art/Head").GetComponent<Image>().sprite = pet.Icon != null ? pet.Icon : Ctx.Theme.fallbackHead;
                string id = pet.PetId;
                button.Clicked += () => SelectPet(id);
                _petButtons.Add(button);
                _petIds.Add(id);
            }
        }

        public void SelectPet(string petId)
        {
            if (_preview != null)
            {
                _preview.ClearPreviews();
            }

            _petId = petId;
            Ctx.Stage.ShowWardrobe(petId);
            _preview = Ctx.Stage.CosmeticsOf(petId);
            for (int i = 0; i < _petButtons.Count; i++)
            {
                _petButtons[i].transform.Find("Art/Selected").gameObject.SetActive(_petIds[i] == petId);
            }

            RefreshItems();
        }

        public void SelectTab(CosmeticSlot slot)
        {
            if (slot != _slot)
            {
                // Leaving a tab: its items are no longer new.
                Ctx.Cosmetics.MarkSlotSeen(_slot);
            }

            if (_preview != null)
            {
                _preview.ClearPreviews();
            }

            _slot = slot;
            _selected = null;
            for (int i = 0; i < Tabs; i++)
            {
                _tabs[i].transform.Find("Art/Selected").gameObject.SetActive(i == (int)slot);
            }

            if (Ctx.Cosmetics.Catalog != null)
            {
                Ctx.Cosmetics.Catalog.ItemsFor(slot, _items);
            }
            else
            {
                _items.Clear();
            }
            RefreshItems();
            SelectItem(_items.Count > 0 ? (Ctx.Cosmetics.Equipped(_petId, slot) ?? _items[0]) : null);
        }

        // -----------------------------------------------------------------
        // Items
        // -----------------------------------------------------------------

        private void RefreshItems()
        {
            if (Ctx == null || _itemTemplate == null)
            {
                return;
            }

            for (int i = 0; i < Tabs; i++)
            {
                _tabs[i].transform.Find("Art/New").gameObject.SetActive(Ctx.Cosmetics.NewCount((CosmeticSlot)i) > 0);
            }

            while (_itemCards.Count < _items.Count)
            {
                HudButton card = Instantiate(_itemTemplate, _itemContent);
                int index = _itemCards.Count;
                card.Clicked += () => SelectItem(index < _items.Count ? _items[index] : null);
                _itemCards.Add(card);
            }

            for (int i = 0; i < _itemCards.Count; i++)
            {
                bool used = i < _items.Count;
                _itemCards[i].gameObject.SetActive(used);
                if (used)
                {
                    FillCard(_itemCards[i].transform, _items[i]);
                }
            }

            UpdateDetail();
        }

        private void FillCard(Transform card, CosmeticItemDefinition item)
        {
            bool owned = Ctx.Cosmetics.Owns(item);
            bool worn = Ctx.Cosmetics.IsEquipped(_petId, item);
            bool starLocked = !owned && !Ctx.Cosmetics.MeetsStarRequirement(item);
            card.Find("Art/Icon").GetComponent<Image>().sprite = item.Icon;
            Transform price = card.Find("Art/Price");
            price.gameObject.SetActive(!owned && !starLocked);
            price.Find("Text").GetComponent<TMP_Text>().SetText("{0}", item.Price);
            card.Find("Art/Owned").gameObject.SetActive(owned && !worn);
            card.Find("Art/Worn").gameObject.SetActive(worn);
            Transform lockGroup = card.Find("Art/Lock");
            lockGroup.gameObject.SetActive(starLocked);
            lockGroup.Find("Text").GetComponent<TMP_Text>().SetText("{0}", item.UnlockStars);
            card.Find("Art/New").gameObject.SetActive(Ctx.Cosmetics.IsNew(item));
            card.Find("Art/Selected").gameObject.SetActive(item == _selected);
        }

        /// <summary>Tries an item on (preview) and shows what the big button will do.</summary>
        public void SelectItem(CosmeticItemDefinition item)
        {
            _selected = item;
            if (_preview != null)
            {
                _preview.Preview(_slot, item);
            }

            if (item != null && item.Slot == CosmeticSlot.Dance)
            {
                Ctx.Stage.Dance(_petId);
            }

            for (int i = 0; i < _itemCards.Count && i < _items.Count; i++)
            {
                _itemCards[i].transform.Find("Art/Selected").gameObject.SetActive(_items[i] == item);
            }

            UpdateDetail();
        }

        private void UpdateDetail()
        {
            CosmeticItemDefinition item = _selected;
            if (item == null)
            {
                _detailName.text = string.Empty;
                _hint.text = string.Empty;
                _action.gameObject.SetActive(false);
                return;
            }

            _action.gameObject.SetActive(true);
            _detailName.text = T(item.NameKey);
            bool owned = Ctx.Cosmetics.Owns(item);
            bool worn = Ctx.Cosmetics.IsEquipped(_petId, item);
            _hint.text = string.Empty;
            if (worn)
            {
                SetLabel(_action, T("menu.takeoff"));
                _actionIcon.sprite = Ctx.Menu.cross;
                _action.Interactable = true;
            }
            else if (owned)
            {
                SetLabel(_action, T("menu.wear"));
                _actionIcon.sprite = Ctx.Menu.check;
                _action.Interactable = true;
            }
            else
            {
                _action.transform.Find("Label").GetComponent<TMP_Text>().SetText(T("menu.buy"), item.Price);
                _actionIcon.sprite = Ctx.Theme.coin;
                bool stars = Ctx.Cosmetics.MeetsStarRequirement(item);
                bool coins = Ctx.Profile.CanAfford(item.Price);
                _action.Interactable = stars && coins;
                if (!stars)
                {
                    _hint.SetText(T("menu.needstars"), item.UnlockStars);
                }
                else if (!coins)
                {
                    _hint.SetText(T("menu.needcoins"), item.Price - Ctx.Profile.Coins);
                }
            }
        }

        /// <summary>The big button: buy and wear, wear, or take off.</summary>
        public void Act()
        {
            CosmeticItemDefinition item = _selected;
            if (item == null)
            {
                return;
            }

            if (Ctx.Cosmetics.IsEquipped(_petId, item))
            {
                Ctx.Cosmetics.Unequip(_petId, item.Slot);
                _preview?.Preview(_slot, null);
            }
            else if (Ctx.Cosmetics.Owns(item))
            {
                Ctx.Cosmetics.Equip(_petId, item);
                EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.Equip);
            }
            else if (Ctx.Cosmetics.TryBuy(item) == PurchaseResult.Bought)
            {
                // Bought things go straight on: that is what the child wanted to see.
                Ctx.Cosmetics.Equip(_petId, item);
                EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.Buy);
            }
            else
            {
                EdgePals.Audio.SoundCues.Raise(EdgePals.Audio.SoundCue.Error);
            }

            if (_preview != null)
            {
                _preview.ClearPreviews();
            }

            RefreshItems();
        }
    }
}
