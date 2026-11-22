using System.Collections.Generic;
using System.IO;
using EdgePals.Core;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.Progression;
using EdgePals.UI;
using NUnit.Framework;
using UnityEngine;

namespace EdgePals.Tests
{
    /// <summary>
    /// P10 rules without a scene: save migration, pet unlocks, the wardrobe (buy, equip, star
    /// locks, "new" badges, persistence through a real save file), localization (fallback,
    /// switching, right-to-left only for real translations) and the parent gate.
    /// </summary>
    public sealed class ProgressionAndMenuTests
    {
        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            ServiceLocator.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            ServiceLocator.Clear();
            foreach (Object o in _created)
            {
                Object.DestroyImmediate(o);
            }

            _created.Clear();
        }

        private T Make<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            return asset;
        }

        private PetCatalog Pets()
        {
            PetDefinition Pet(string id, PetUnlockRule rule, int amount)
            {
                var pet = Make<PetDefinition>();
                pet.EditorSetup(id, id, PetSpecies.Puppy, Color.white, Color.white, Color.white, PetStats.Default, "sig", PetDance.Spin, "v");
                pet.EditorSetUnlock(rule, amount, "sig.desc");
                return pet;
            }

            var catalog = Make<PetCatalog>();
            var all = new List<PetDefinition>
            {
                Pet("biscuit", PetUnlockRule.Free, 0), Pet("luna", PetUnlockRule.FinishRaces, 1), Pet("clover", PetUnlockRule.CollectStars, 10)
            };
            catalog.EditorSet(all, all[0]);
            return catalog;
        }

        private CosmeticItemDefinition Item(string id, CosmeticSlot slot, int price, int stars = 0)
        {
            var item = Make<CosmeticItemDefinition>();
            item.EditorSetup(id, slot, price, stars, null, null, Color.white, Color.white, false, PetDance.Spin);
            return item;
        }

        // -----------------------------------------------------------------
        // Save
        // -----------------------------------------------------------------

        [Test]
        public void SaveVersion1_MigratesToVersion2_KeepingProgress()
        {
            string v1 = "{\"saveVersion\":1,\"pawCoins\":250,\"totalStars\":7,\"selectedPetId\":\"luna\",\"unlockedPetIds\":[\"biscuit\",\"luna\"]," +
                        "\"trackRecords\":[{\"trackId\":\"meadow_01\",\"bestTimeSeconds\":80.5,\"bestStars\":2}," +
                        "{\"trackId\":\"river_01\",\"bestTimeSeconds\":0,\"bestStars\":0}],\"lastSavedUnixTime\":0}";
            SaveData data = JsonUtility.FromJson<SaveData>(v1);
            data.SanitiseAfterLoad();

            Assert.IsTrue(data.MigrateToCurrent());
            Assert.AreEqual(SaveData.CurrentSaveVersion, data.saveVersion);
            Assert.AreEqual(250, data.pawCoins, "Coins survive.");
            Assert.AreEqual(7, data.totalStars, "Stars survive.");
            Assert.AreEqual("luna", data.selectedPetId);
            Assert.AreEqual(1, data.racesFinished, "Races finished are inferred from finished track records.");
            Assert.AreEqual(1, data.selectedDifficulty, "Normal bots by default.");
            Assert.IsFalse(data.onlinePlayAllowed, "Online play stays off until a parent switches it on.");
            Assert.IsNotNull(data.ownedCosmeticIds);
            Assert.IsNotNull(data.petLoadouts);
            Assert.IsFalse(data.MigrateToCurrent(), "Migrating twice changes nothing.");
        }

        [Test]
        public void HatBoughtAndWorn_PersistsThroughARealSaveFile()
        {
            string file = "edgepals_test_" + System.Guid.NewGuid().ToString("N") + ".json";
            var save = new SaveService(file);
            save.Initialize();
            try
            {
                var profile = new ProfileService(save, Pets());
                profile.Initialize();
                var catalog = Make<CosmeticCatalog>();
                CosmeticItemDefinition hat = Item("hat_test", CosmeticSlot.Hat, 40);
                catalog.EditorSet(new List<CosmeticItemDefinition> { hat }, null);
                var wardrobe = new CosmeticsService(catalog, profile);
                wardrobe.Initialize();
                profile.AddCoins(100);
                Assert.AreEqual(PurchaseResult.Bought, wardrobe.TryBuy(hat));
                Assert.IsTrue(wardrobe.Equip("biscuit", hat));

                // "Restart the game": a new service reads the same file.
                var reloaded = new SaveService(file);
                reloaded.Initialize();
                Assert.AreEqual(60, reloaded.Data.pawCoins);
                CollectionAssert.Contains(reloaded.Data.ownedCosmeticIds, "hat_test");
                Assert.AreEqual("hat_test", reloaded.Data.GetOrCreateLoadout("biscuit").Get((int)CosmeticSlot.Hat));
            }
            finally
            {
                string path = save.SaveFilePath;
                foreach (string candidate in new[] { path, path + ".bak", path + ".tmp" })
                {
                    if (File.Exists(candidate))
                    {
                        File.Delete(candidate);
                    }
                }
            }
        }

        // -----------------------------------------------------------------
        // Pets
        // -----------------------------------------------------------------

        [Test]
        public void Pets_UnlockByPlaying_AndOnlyUnlockedPetsCanBeChosen()
        {
            var profile = new ProfileService(null, Pets());
            profile.Initialize();
            PetDefinition luna = profile.Pets.Find("luna");
            PetDefinition clover = profile.Pets.Find("clover");

            Assert.IsTrue(profile.IsPetUnlocked(profile.Pets.Find("biscuit")), "The mascot is free.");
            Assert.IsFalse(profile.IsPetUnlocked(luna));
            Assert.IsFalse(profile.SelectPet("luna"), "A locked pet cannot be chosen.");

            profile.Data.racesFinished = 1;
            profile.Commit();
            Assert.IsTrue(profile.IsPetUnlocked(luna), "One finished race unlocks Luna.");
            Assert.AreEqual(luna, profile.TakeNewlyUnlocked(), "The menu is told about the new pet.");
            Assert.IsNull(profile.TakeNewlyUnlocked());
            Assert.IsTrue(profile.SelectPet("luna"));
            Assert.AreEqual(luna, profile.SelectedPet);

            Assert.AreEqual(0, profile.UnlockProgress(clover));
            profile.Data.totalStars = 10;
            profile.Commit();
            Assert.IsTrue(profile.IsPetUnlocked(clover), "Ten stars unlock Clover.");
        }

        // -----------------------------------------------------------------
        // Wardrobe
        // -----------------------------------------------------------------

        [Test]
        public void Wardrobe_BuyEquipUnequip_StarLocks_AndNewBadges()
        {
            var profile = new ProfileService(null, Pets());
            profile.Initialize();
            var catalog = Make<CosmeticCatalog>();
            CosmeticItemDefinition hat = Item("hat_a", CosmeticSlot.Hat, 50);
            CosmeticItemDefinition crown = Item("hat_crown", CosmeticSlot.Hat, 20, 5);
            CosmeticItemDefinition specs = Item("glasses_a", CosmeticSlot.Glasses, 30);
            catalog.EditorSet(new List<CosmeticItemDefinition> { hat, crown, specs }, null);
            var wardrobe = new CosmeticsService(catalog, profile);
            wardrobe.Initialize();
            int changes = 0;
            wardrobe.Changed += () => changes++;

            Assert.AreEqual(PurchaseResult.NotEnoughCoins, wardrobe.TryBuy(hat));
            Assert.IsFalse(wardrobe.Owns(hat), "A failed purchase leaves nothing behind.");
            Assert.IsFalse(wardrobe.Equip("biscuit", hat), "Cannot wear what is not owned.");

            profile.AddCoins(120);
            Assert.AreEqual(PurchaseResult.Bought, wardrobe.TryBuy(hat));
            Assert.AreEqual(70, profile.Coins, "Coins are spent once.");
            Assert.AreEqual(PurchaseResult.AlreadyOwned, wardrobe.TryBuy(hat));
            Assert.AreEqual(70, profile.Coins);

            Assert.AreEqual(PurchaseResult.NeedsMoreStars, wardrobe.TryBuy(crown), "The crown needs 5 stars.");
            profile.Data.totalStars = 5;
            Assert.AreEqual(PurchaseResult.Bought, wardrobe.TryBuy(crown));

            Assert.IsTrue(wardrobe.Equip("biscuit", hat));
            Assert.AreEqual(hat, wardrobe.Equipped("biscuit", CosmeticSlot.Hat));
            Assert.IsNull(wardrobe.Equipped("luna", CosmeticSlot.Hat), "Outfits are per pet.");
            Assert.IsTrue(wardrobe.Equip("biscuit", crown));
            Assert.AreEqual(crown, wardrobe.Equipped("biscuit", CosmeticSlot.Hat), "One item per slot.");
            wardrobe.Unequip("biscuit", CosmeticSlot.Hat);
            Assert.IsNull(wardrobe.Equipped("biscuit", CosmeticSlot.Hat));

            Assert.AreEqual(2, wardrobe.NewCount(CosmeticSlot.Hat));
            Assert.IsTrue(wardrobe.IsNew(specs));
            wardrobe.MarkSlotSeen(CosmeticSlot.Hat);
            Assert.AreEqual(0, wardrobe.NewCount(CosmeticSlot.Hat), "Opening a tab clears its badges.");
            Assert.IsTrue(wardrobe.IsNew(specs), "Other tabs keep theirs.");
            Assert.Greater(changes, 0, "Listeners hear about every change.");
        }

        // -----------------------------------------------------------------
        // Localization
        // -----------------------------------------------------------------

        [Test]
        public void Localization_SwitchesAtRuntime_FallsBackToEnglish_RtlOnlyForRealText()
        {
            LocalizationTable en = Make<LocalizationTable>();
            en.EditorSet("en", "English", false, new List<LocalizedEntry>
            {
                new LocalizedEntry { key = "menu.play", text = "Play" }, new LocalizedEntry { key = "menu.back", text = "Back" }
            });
            LocalizationTable ur = Make<LocalizationTable>();
            ur.EditorSet("ur", "Urdu", true, new List<LocalizedEntry> { new LocalizedEntry { key = "menu.play", text = "TODO(ur): Play" } });
            var set = Make<LocalizationSet>();
            set.EditorSet(new List<LocalizationTable> { en, ur });

            var strings = new LocalizationService(set, "en");
            int changed = 0;
            strings.LanguageChanged += () => changed++;
            Assert.AreEqual("Play", strings.Get("menu.play"));
            Assert.AreEqual("ur", strings.NextLanguage());

            Assert.IsTrue(strings.SetLanguage("ur"));
            Assert.AreEqual(1, changed, "Everything on screen is told to refresh.");
            Assert.AreEqual("TODO(ur): Play", strings.Get("menu.play"));
            Assert.AreEqual("Back", strings.Get("menu.back"), "Missing translations fall back to English.");
            Assert.AreEqual("menu.unknown", strings.Get("menu.unknown"), "Unknown keys show the key, never nothing.");
            Assert.IsTrue(strings.RightToLeft);
            Assert.IsFalse(strings.IsRightToLeft("TODO(ur): Play"), "Placeholders stay left to right.");
            Assert.IsTrue(strings.IsRightToLeft("کھیلو"), "Real Urdu is laid out right to left.");

            Assert.IsTrue(strings.SetLanguage("xx"), "An unknown language falls back to English.");
            Assert.AreEqual("en", strings.LanguageCode);
        }

        // -----------------------------------------------------------------
        // Parent gate
        // -----------------------------------------------------------------

        [Test]
        public void ParentGate_NeedsTheHoldThenTheRightAnswer()
        {
            var gate = new ParentGate(1234);
            gate.TypeDigit(5);
            Assert.AreEqual(string.Empty, gate.Typed, "Nothing can be typed before the hold.");
            Assert.IsFalse(gate.Submit());

            gate.Hold(1.5f, true);
            gate.Hold(0.1f, false);
            Assert.IsFalse(gate.HoldComplete, "Letting go restarts the hold.");
            gate.Hold(ParentGate.HoldSeconds, true);
            Assert.IsTrue(gate.HoldComplete);
            Assert.GreaterOrEqual(gate.A, 6);
            Assert.LessOrEqual(gate.B, 9);

            int wrong = gate.A * gate.B + 1;
            foreach (char c in wrong.ToString())
            {
                gate.TypeDigit(c - '0');
            }

            Assert.IsFalse(gate.Submit(), "A wrong answer does not open the gate.");
            Assert.AreEqual(string.Empty, gate.Typed, "...and asks a new question.");

            foreach (char c in (gate.A * gate.B).ToString())
            {
                gate.TypeDigit(c - '0');
            }

            Assert.IsTrue(gate.Submit());
            Assert.IsTrue(gate.Passed);
        }
    }
}
