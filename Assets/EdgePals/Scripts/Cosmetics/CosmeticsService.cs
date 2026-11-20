using System;
using EdgePals.Core;
using EdgePals.Data;
using EdgePals.Progression;

namespace EdgePals.Cosmetics
{
    /// <summary>What happened when the player tried to buy an item.</summary>
    public enum PurchaseResult
    {
        Bought = 0,
        AlreadyOwned = 1,
        NotEnoughCoins = 2,
        NeedsMoreStars = 3,
        Unknown = 4
    }

    /// <summary>
    /// The wardrobe's rules (P10): owning, buying (Paw Coins through the
    /// <see cref="ProfileService"/>), equipping per pet, and the "new" badges. UI asks this
    /// service; it never edits the save directly. Every change is saved and raises
    /// <see cref="Changed"/>, which <see cref="PetCosmetics"/> on visible pets listens to.
    /// </summary>
    public sealed class CosmeticsService : IGameService
    {
        private CosmeticCatalog _catalog;
        private readonly ProfileService _profile;

        public CosmeticsService(CosmeticCatalog catalog, ProfileService profile)
        {
            _catalog = catalog;
            _profile = profile;
        }

        /// <summary>Raised after a purchase, equip, unequip or "seen" change.</summary>
        public event Action Changed;

        public CosmeticCatalog Catalog => _catalog;

        private SaveData Data => _profile.Data;

        public void Initialize()
        {
            _profile.Changed += RaiseChanged;
        }

        public void Shutdown()
        {
            _profile.Changed -= RaiseChanged;
            Changed = null;
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
        }

        /// <summary>The registered service, or one made from <paramref name="catalog"/> (scenes and tests without the bootstrap).</summary>
        public static CosmeticsService Ensure(CosmeticCatalog catalog = null)
        {
            if (ServiceLocator.TryGet(out CosmeticsService service))
            {
                if (service._catalog == null && catalog != null)
                {
                    service._catalog = catalog;
                }

                return service;
            }

            service = new CosmeticsService(catalog, ProfileService.Ensure());
            service.Initialize();
            ServiceLocator.Register(service);
            return service;
        }

        // -----------------------------------------------------------------
        // Owning and buying
        // -----------------------------------------------------------------

        public bool Owns(CosmeticItemDefinition item)
        {
            return item != null && (item.Price == 0 && item.UnlockStars == 0 || Data.ownedCosmeticIds.Contains(item.ItemId));
        }

        public bool MeetsStarRequirement(CosmeticItemDefinition item)
        {
            return item != null && _profile.Stars >= item.UnlockStars;
        }

        public bool CanBuy(CosmeticItemDefinition item)
        {
            return item != null && !Owns(item) && MeetsStarRequirement(item) && _profile.CanAfford(item.Price);
        }

        public PurchaseResult TryBuy(CosmeticItemDefinition item)
        {
            if (item == null)
            {
                return PurchaseResult.Unknown;
            }

            if (Owns(item))
            {
                return PurchaseResult.AlreadyOwned;
            }

            if (!MeetsStarRequirement(item))
            {
                return PurchaseResult.NeedsMoreStars;
            }

            // Recorded before spending, so the single save that TrySpendCoins does holds both.
            Data.ownedCosmeticIds.Add(item.ItemId);
            if (!_profile.TrySpendCoins(item.Price))
            {
                Data.ownedCosmeticIds.Remove(item.ItemId);
                return PurchaseResult.NotEnoughCoins;
            }

            return PurchaseResult.Bought;
        }

        // -----------------------------------------------------------------
        // Equipping
        // -----------------------------------------------------------------

        /// <summary>What a pet wears in a slot, or null.</summary>
        public CosmeticItemDefinition Equipped(string petId, CosmeticSlot slot)
        {
            if (_catalog == null || string.IsNullOrEmpty(petId))
            {
                return null;
            }

            for (int i = 0; i < Data.petLoadouts.Count; i++)
            {
                if (Data.petLoadouts[i].petId == petId)
                {
                    return _catalog.Find(Data.petLoadouts[i].Get((int)slot));
                }
            }

            return null;
        }

        public bool IsEquipped(string petId, CosmeticItemDefinition item)
        {
            return item != null && Equipped(petId, item.Slot) == item;
        }

        /// <summary>Puts an owned item on a pet (replacing whatever was in that slot).</summary>
        public bool Equip(string petId, CosmeticItemDefinition item)
        {
            if (item == null || string.IsNullOrEmpty(petId) || !Owns(item))
            {
                return false;
            }

            Data.GetOrCreateLoadout(petId).Set((int)item.Slot, item.ItemId);
            _profile.Commit();
            return true;
        }

        public void Unequip(string petId, CosmeticSlot slot)
        {
            if (string.IsNullOrEmpty(petId))
            {
                return;
            }

            Data.GetOrCreateLoadout(petId).Set((int)slot, string.Empty);
            _profile.Commit();
        }

        // -----------------------------------------------------------------
        // "New" badges
        // -----------------------------------------------------------------

        public bool IsNew(CosmeticItemDefinition item)
        {
            return item != null && !Data.seenCosmeticIds.Contains(item.ItemId);
        }

        /// <summary>Marks every item of a slot as seen (the tab was opened). Saves once.</summary>
        public void MarkSlotSeen(CosmeticSlot slot)
        {
            if (_catalog == null)
            {
                return;
            }

            bool changed = false;
            for (int i = 0; i < _catalog.Items.Count; i++)
            {
                CosmeticItemDefinition item = _catalog.Items[i];
                if (item != null && item.Slot == slot && !Data.seenCosmeticIds.Contains(item.ItemId))
                {
                    Data.seenCosmeticIds.Add(item.ItemId);
                    changed = true;
                }
            }

            if (changed)
            {
                _profile.Commit();
            }
        }

        public int NewCount(CosmeticSlot slot)
        {
            int count = 0;
            if (_catalog == null)
            {
                return 0;
            }

            for (int i = 0; i < _catalog.Items.Count; i++)
            {
                CosmeticItemDefinition item = _catalog.Items[i];
                if (item != null && item.Slot == slot && IsNew(item))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
