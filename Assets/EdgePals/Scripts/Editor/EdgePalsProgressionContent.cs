using System.Collections.Generic;
using EdgePals.Data;
using EdgePals.Gameplay;
using EdgePals.Progression;
using EdgePals.Session;
using EdgePals.UI;
using EdgePals.Worlds;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EdgePals.EditorTools
{
    /// <summary>
    /// P12 content, all generated (no downloads): the reward table, unlock rules, daily
    /// missions, the sticker album (a page per world from its tracks' golden paws, a trophy
    /// page and a treasures page), daily gifts, pet levels, the golden paw and hunt letter
    /// prefabs, and their wiring into the session catalog and the Race01 scene.
    /// Tools > EdgePals > Progression > Build Progression Content (part of Build Everything).
    /// </summary>
    public static class EdgePalsProgressionContent
    {
        public const string Folder = "Assets/EdgePals/Data/Progression";
        public const string ConfigPath = Folder + "/ProgressionConfig.asset";
        public const string PawPrefabPath = "Assets/EdgePals/Prefabs/Gameplay/GoldenPaw.prefab";
        public const string LetterPrefabPath = "Assets/EdgePals/Prefabs/Gameplay/HuntLetter.prefab";
        private const string MaterialFolder = "Assets/EdgePals/Art/Materials/Progression";
        private const string Race01Path = "Assets/EdgePals/Scenes/Race01.unity";

        private static readonly string[] WorldOrder = { "meadow", "river", "snow", "desert", "volcano" };

        private static readonly Dictionary<string, Color> WorldTint = new Dictionary<string, Color>
        {
            { "meadow", new Color(0.62f, 0.9f, 0.55f) },
            { "river", new Color(0.55f, 0.8f, 1f) },
            { "snow", new Color(0.85f, 0.88f, 1f) },
            { "desert", new Color(1f, 0.86f, 0.5f) },
            { "volcano", new Color(1f, 0.6f, 0.5f) }
        };

        private static readonly Dictionary<string, string> PageReward = new Dictionary<string, string>
        {
            { "meadow", "hat_flowers" }, { "river", "trail_ocean" }, { "snow", "hat_beanie" }, { "desert", "glasses_star" },
            { "volcano", "neck_bell" }, { "trophies", "hat_crown" }, { "treasures", "trail_rainbow" }
        };

        [MenuItem("Tools/EdgePals/Progression/Build Progression Content", priority = 90)]
        public static void BuildFromMenu()
        {
            BuildAll();
        }

        /// <summary>P12 in one go after a code change: menu icons (gift, golden paw), progression content, then the menus.</summary>
        [MenuItem("Tools/EdgePals/Progression/Build Progression And Menus", priority = 91)]
        public static void BuildWithMenus()
        {
            EdgePals.EditorTools.UI.EdgePalsCosmeticsContent.BuildAll();
            if (BuildAll())
            {
                EdgePals.EditorTools.UI.EdgePalsMenuContent.BuildAll();
            }
        }

        public static bool BuildAll()
        {
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Folder);
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(MaterialFolder);
            var sessions = AssetDatabase.LoadAssetAtPath<SessionCatalog>(EdgePalsSessionContent.CatalogPath);
            var menu = AssetDatabase.LoadAssetAtPath<MenuTheme>(EdgePals.EditorTools.UI.EdgePalsCosmeticsContent.MenuThemePath);
            var hud = AssetDatabase.LoadAssetAtPath<HudTheme>(EdgePals.EditorTools.UI.EdgePalsHudContent.ThemePath);
            if (sessions == null || menu == null || hud == null)
            {
                Debug.LogError("[EdgePals] Build the session content, HUD and wardrobe first (Build Everything).");
                return false;
            }

            RewardTable rewards = GetOrCreate<RewardTable>("RewardTable");
            UnlockRuleSet unlocks = GetOrCreate<UnlockRuleSet>("UnlockRules");
            unlocks.EditorSet(UnlockRules(sessions));
            EditorUtility.SetDirty(unlocks);

            MissionPool pool = GetOrCreate<MissionPool>("MissionPool");
            pool.EditorSet(Missions());
            EditorUtility.SetDirty(pool);

            StickerAlbum album = GetOrCreate<StickerAlbum>("StickerAlbum");
            album.EditorSet(Pages(sessions, menu, hud));
            EditorUtility.SetDirty(album);

            DailyGiftTable gifts = GetOrCreate<DailyGiftTable>("DailyGifts");
            gifts.EditorSet(new List<DailyGift>
            {
                new DailyGift { coins = 20 }, new DailyGift { coins = 10, stickerId = "gift.0" }, new DailyGift { coins = 30 },
                new DailyGift { coins = 10, stickerId = "gift.1" }, new DailyGift { coins = 25 }, new DailyGift { coins = 10, stickerId = "gift.2" },
                new DailyGift { coins = 15, stickerId = "gift.3" }
            });
            EditorUtility.SetDirty(gifts);

            PetLevelTable levels = GetOrCreate<PetLevelTable>("PetLevels");
            string[] levelItems = { "fur_strawberry", "dance_spin", "fur_mint", "dance_swirl", "fur_lavender", "dance_hops", "fur_sunshine", "dance_wiggle", "fur_sky", "dance_jump" };
            int[] levelAt = { 3, 5, 7, 9, 11, 13, 15, 17, 19, 20 };
            var levelRewards = new List<LevelReward>();
            for (int i = 0; i < levelItems.Length; i++)
            {
                levelRewards.Add(new LevelReward { level = levelAt[i], cosmeticId = levelItems[i] });
            }

            levels.EditorSet(60, 20, levelRewards);
            EditorUtility.SetDirty(levels);

            ProgressionConfig config = GetOrCreate<ProgressionConfig>("ProgressionConfig");
            config.EditorSet(rewards, unlocks, pool, album, gifts, levels);
            EditorUtility.SetDirty(config);
            sessions.EditorSetProgression(config);
            EditorUtility.SetDirty(sessions);

            GameObject paw = BuildPawPrefab();
            GameObject letter = BuildLetterPrefab(hud.font);
            AssetDatabase.SaveAssets();
            WireRaceScene(paw, letter);
            Debug.Log("[EdgePals] Progression built: " + pool.Missions.Count + " missions, " + album.Pages.Count + " album pages with " +
                      album.StickerCount + " stickers, golden paw and letter prefabs.");
            return true;
        }

        public static GameObject LoadPawPrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(PawPrefabPath);

        public static GameObject LoadLetterPrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(LetterPrefabPath);

        private static T GetOrCreate<T>(string name) where T : ScriptableObject
        {
            string path = Folder + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        // -----------------------------------------------------------------
        // Rules, missions, album
        // -----------------------------------------------------------------

        private static List<UnlockRule> UnlockRules(SessionCatalog sessions)
        {
            var rules = new List<UnlockRule>
            {
                new UnlockRule { target = UnlockTarget.Pet, targetId = "biscuit", condition = UnlockCondition.Free },
                new UnlockRule { target = UnlockTarget.Pet, targetId = "luna", condition = UnlockCondition.FinishCup, conditionId = "sunny_cup" },
                new UnlockRule { target = UnlockTarget.Pet, targetId = "clover", condition = UnlockCondition.TotalStars, amount = 15 },
                new UnlockRule { target = UnlockTarget.Pet, targetId = "pepper", condition = UnlockCondition.FinishCup, conditionId = "splash_cup" }
            };

            for (int i = 0; i < sessions.Cups.Count; i++)
            {
                CupDefinition cup = sessions.Cups[i];
                rules.Add(string.IsNullOrEmpty(cup.RequiresCupId)
                    ? new UnlockRule { target = UnlockTarget.Cup, targetId = cup.CupId, condition = UnlockCondition.Free }
                    : new UnlockRule { target = UnlockTarget.Cup, targetId = cup.CupId, condition = UnlockCondition.FinishCup, conditionId = cup.RequiresCupId });
            }

            return rules;
        }

        private static List<MissionDefinition> Missions()
        {
            var list = new List<MissionDefinition>
            {
                Mission("jumps_20", MissionKind.Jumps, 20, "mission.jumps", 20),
                Mission("jumps_40", MissionKind.Jumps, 40, "mission.jumps", 30),
                Mission("slides_15", MissionKind.Slides, 15, "mission.slides", 20),
                Mission("coins_50", MissionKind.CollectCoins, 50, "mission.coins", 20),
                Mission("coins_120", MissionKind.CollectCoins, 120, "mission.coins", 30),
                Mission("powerups_3", MissionKind.UsePowerUps, 3, "mission.powerups", 25),
                Mission("top2_1", MissionKind.FinishTopTwo, 1, "mission.top2.once", 30),
                Mission("top2_3", MissionKind.FinishTopTwo, 3, "mission.top2", 40),
                Mission("perfect_10", MissionKind.PerfectActions, 10, "mission.perfect", 25),
                Mission("stars_5", MissionKind.CollectStars, 5, "mission.stars", 25),
                Mission("nearmiss_5", MissionKind.NearMisses, 5, "mission.nearmiss", 25),
                Mission("races_3", MissionKind.FinishRaces, 3, "mission.races", 25)
            };

            foreach (string world in WorldOrder)
            {
                list.Add(Mission("cup_" + world, MissionKind.CupRoundInWorld, 1, "mission.cup." + world, 30, "mission." + world, world));
            }

            return list;
        }

        private static MissionDefinition Mission(string id, MissionKind kind, int target, string key, int coins, string sticker = "", string world = "")
        {
            string path = Folder + "/Missions/Mission_" + id + ".asset";
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(Folder + "/Missions");
            var mission = AssetDatabase.LoadAssetAtPath<MissionDefinition>(path);
            if (mission == null)
            {
                mission = ScriptableObject.CreateInstance<MissionDefinition>();
                AssetDatabase.CreateAsset(mission, path);
            }

            mission.EditorSetup(id, kind, target, key, coins, sticker, world);
            EditorUtility.SetDirty(mission);
            return mission;
        }

        private static List<StickerPage> Pages(SessionCatalog sessions, MenuTheme menu, HudTheme hud)
        {
            var worlds = AssetDatabase.LoadAssetAtPath<WorldCatalog>(EdgePals.EditorTools.Worlds.EdgePalsWorldContent.WorldCatalogPath);
            var pages = new List<StickerPage>();
            foreach (string world in WorldOrder)
            {
                WorldTheme theme = worlds != null ? worlds.Find(world) : null;
                pages.Add(new StickerPage
                {
                    pageId = "world." + world, nameKey = "album.page." + world, icon = theme != null ? theme.Icon : menu.sticker,
                    tint = WorldTint[world], rewardCosmeticId = PageReward[world]
                });
            }

            // Golden paws: the page of the world each track starts in.
            int pawsPerTrack = 2;
            if (sessions.Tracks != null)
            {
                foreach (TrackDefinition track in sessions.Tracks.Tracks)
                {
                    if (track == null || track.IsEndless)
                    {
                        continue;
                    }

                    string world = track.HasLegs && track.Legs[0].world != null ? track.Legs[0].world.WorldId : "meadow";
                    StickerPage page = pages.Find(p => p.pageId == "world." + world) ?? pages[0];
                    for (int i = 0; i < pawsPerTrack; i++)
                    {
                        page.stickers.Add(new StickerDefinition
                        {
                            stickerId = StickerAlbum.PawStickerId(track.TrackId, i), source = StickerSource.GoldenPaw, icon = menu.goldenPaw,
                            tint = page.tint
                        });
                    }
                }
            }

            foreach (StickerPage page in pages)
            {
                string world = page.pageId.Substring("world.".Length);
                page.stickers.Add(new StickerDefinition
                {
                    stickerId = "mission." + world, source = StickerSource.Mission, icon = page.icon, tint = Color.white
                });
            }

            var trophies = new StickerPage
            {
                pageId = "trophies", nameKey = "album.page.trophies", icon = menu.trophy, tint = new Color(1f, 0.85f, 0.4f),
                rewardCosmeticId = PageReward["trophies"]
            };
            foreach (CupDefinition cup in sessions.Cups)
            {
                trophies.stickers.Add(new StickerDefinition
                {
                    stickerId = ProfileService.TrophyStickerId(cup.CupId), source = StickerSource.Trophy, icon = menu.trophy, tint = new Color(1f, 0.85f, 0.4f)
                });
            }

            pages.Add(trophies);

            var treasures = new StickerPage
            {
                pageId = "treasures", nameKey = "album.page.treasures", icon = menu.gift, tint = new Color(0.85f, 0.78f, 1f),
                rewardCosmeticId = PageReward["treasures"]
            };
            treasures.stickers.Add(new StickerDefinition { stickerId = "letters.paws", source = StickerSource.LetterHunt, icon = hud.star, tint = new Color(1f, 0.8f, 0.3f) });
            var pets = EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog();
            for (int i = 0; i < 4; i++)
            {
                Sprite head = pets != null && i < pets.Pets.Count && pets.Pets[i].Icon != null ? pets.Pets[i].Icon : hud.fallbackHead;
                treasures.stickers.Add(new StickerDefinition { stickerId = "gift." + i, source = StickerSource.DailyGift, icon = head, tint = new Color(1f, 0.75f, 0.8f) });
            }

            pages.Add(treasures);
            return pages;
        }

        // -----------------------------------------------------------------
        // Prefabs
        // -----------------------------------------------------------------

        private static Material Toon(string name, Color colour, bool glow)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find(glow ? "EdgePals/ToonGlow" : "EdgePals/Toon") ?? Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", colour);
            if (glow && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.2f));
                material.SetFloat("_EmissionStrength", 0.6f);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }

        private static GameObject BuildPawPrefab()
        {
            Material gold = Toon("M_GoldenPaw", new Color(1f, 0.8f, 0.25f), true);
            var root = new GameObject("GoldenPaw");
            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.1f, 0f);
            trigger.radius = 0.75f;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            Part(PrimitiveType.Sphere, visual.transform, "Pad", new Vector3(0f, -0.12f, 0f), new Vector3(0.62f, 0.52f, 0.2f), gold);
            float[] x = { -0.34f, -0.12f, 0.12f, 0.34f };
            float[] y = { 0.18f, 0.33f, 0.33f, 0.18f };
            for (int i = 0; i < 4; i++)
            {
                Part(PrimitiveType.Sphere, visual.transform, "Toe" + i, new Vector3(x[i], y[i], 0f), new Vector3(0.22f, 0.26f, 0.16f), gold);
            }

            // One mesh, one draw call (the race keeps to its draw budget).
            MergeChildren(visual, gold, "GoldenPaw");
            var pickup = root.AddComponent<SpecialPickup>();
            pickup.EditorSetup(visual, null);
            return SavePrefab(root, PawPrefabPath);
        }

        private static GameObject BuildLetterPrefab(TMP_FontAsset font)
        {
            Material disc = Toon("M_HuntLetter", new Color(1f, 0.55f, 0.45f), false);
            var root = new GameObject("HuntLetter");
            var trigger = root.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.2f, 0f);
            trigger.radius = 0.8f;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            GameObject face = Part(PrimitiveType.Cylinder, visual.transform, "Disc", Vector3.zero, new Vector3(1.1f, 0.06f, 1.1f), disc);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var textObject = new GameObject("Letter");
            textObject.transform.SetParent(visual.transform, false);
            textObject.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            var text = textObject.AddComponent<TextMeshPro>();
            text.font = font;
            text.text = "P";
            text.fontSize = 7f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.rectTransform.sizeDelta = new Vector2(1f, 1f);
            var pickup = root.AddComponent<SpecialPickup>();
            pickup.EditorSetup(visual, text);
            var serialized = new SerializedObject(pickup);
            serialized.FindProperty("spinDegreesPerSecond").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root, LetterPrefabPath);
        }

        /// <summary>Combines the primitive parts under <paramref name="visual"/> into one saved mesh with one renderer.</summary>
        private static void MergeChildren(GameObject visual, Material material, string meshName)
        {
            MeshFilter[] filters = visual.GetComponentsInChildren<MeshFilter>();
            var combine = new CombineInstance[filters.Length];
            Matrix4x4 toVisual = visual.transform.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                combine[i] = new CombineInstance { mesh = filters[i].sharedMesh, transform = toVisual * filters[i].transform.localToWorldMatrix };
            }

            var mesh = new Mesh { name = meshName };
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();
            string folder = EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.GeneratedModels + "/Progression";
            EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.EnsureFolder(folder);
            Mesh saved = EdgePals.EditorTools.Visuals.EdgePalsVisualsContent.SaveMesh(mesh, folder + "/" + meshName + ".asset");
            for (int i = 0; i < filters.Length; i++)
            {
                Object.DestroyImmediate(filters[i].gameObject);
            }

            var body = new GameObject("Body");
            body.transform.SetParent(visual.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = saved;
            var renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            try
            {
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Gives the Race01 director the two prefabs (without regenerating the scene).</summary>
        private static void WireRaceScene(GameObject paw, GameObject letter)
        {
            if (!System.IO.File.Exists(Race01Path))
            {
                return;
            }

            var scene = EditorSceneManager.OpenScene(Race01Path, OpenSceneMode.Single);
            RaceDirector director = Object.FindAnyObjectByType<RaceDirector>();
            if (director == null)
            {
                Debug.LogWarning("[EdgePals] Race01 has no RaceDirector; golden paws not wired.");
                return;
            }

            var serialized = new SerializedObject(director);
            serialized.FindProperty("goldenPawPrefab").objectReferenceValue = paw;
            serialized.FindProperty("letterPrefab").objectReferenceValue = letter;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
