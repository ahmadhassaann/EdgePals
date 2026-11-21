using System.Collections.Generic;
using EdgePals.Cosmetics;
using EdgePals.Data;
using EdgePals.UI;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.UI
{
    /// <summary>
    /// P10 menus: string tables (English + Urdu placeholders), credits, the loading overlay,
    /// every menu screen prefab, the MainMenu and Results scenes, and the GameConfig links the
    /// bootstrap uses to create the profile, wardrobe and language services.
    /// Needs the HUD (P09) and the wardrobe content built first.
    /// </summary>
    public static class EdgePalsMenuContent
    {
        private const string GameConfigPath = "Assets/EdgePals/Data/GameConfig.asset";

        [MenuItem("Tools/EdgePals/UI/Build Menus", priority = 82)]
        public static void BuildMenu()
        {
            BuildAll();
        }

        public static bool BuildAll()
        {
            var hud = AssetDatabase.LoadAssetAtPath<HudTheme>(EdgePalsHudContent.ThemePath);
            var menu = AssetDatabase.LoadAssetAtPath<MenuTheme>(EdgePalsCosmeticsContent.MenuThemePath);
            if (hud == null || menu == null || hud.font == null)
            {
                Debug.LogError("[EdgePals] Build the race HUD and the wardrobe content first (Build Everything).");
                return false;
            }

            menu.hud = hud;
            EditorUtility.SetDirty(menu);
            LocalizationSet strings = EdgePalsStrings.BuildAll();
            EdgePalsMenuScenes.BuildCredits();
            var factory = new MenuFactory(new HudFactory(hud), menu);
            GameObject loading = EdgePalsMenuScenes.BuildLoadingOverlay(factory.H);

            var paths = new List<string>();
            foreach (GameObject prefab in EdgePalsMenuScreens.BuildAll(factory))
            {
                paths.Add(AssetDatabase.GetAssetPath(prefab));
            }

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config != null)
            {
                config.EditorSetMenuData(EdgePals.EditorTools.Pets.EdgePalsPetBuilder.LoadCatalog(),
                    AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(EdgePalsCosmeticsContent.CatalogPath), strings, loading);
                EditorUtility.SetDirty(config);
            }

            AssetDatabase.SaveAssets();
            var data = new EdgePalsMenuScenes.MenuData();
            EdgePalsMenuScenes.BuildMainMenu(paths, data);
            EdgePalsMenuScenes.BuildResults(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[EdgePals] Menus built: " + paths.Count + " screens, MainMenu and Results scenes, loading overlay, " +
                      strings.Tables.Count + " languages.");
            return true;
        }
    }
}
